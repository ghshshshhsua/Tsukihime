using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Moonlit.Unity
{
    internal sealed class ArtCnnStage : IDisposable
    {
        const int MaximumPixels = 20000000;
        const long CacheBytes = 128L * 1024 * 1024;
        readonly Dictionary<(string, int), Texture2D> images = new Dictionary<(string, int), Texture2D>();
        readonly LinkedList<(string, int)> recent = new LinkedList<(string, int)>();
        readonly string workerPath;
        Process worker;
        Task<byte[]> pending;
        (string key, int scale) pendingKey;
        int pendingWidth, pendingHeight;
        float started;
        bool failed;

        public bool Available => !failed && workerPath != null;
        public bool Enabled { get; }
        public int Completed { get; private set; }

        public ArtCnnStage()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer ||
                Environment.GetCommandLineArgs().Contains("--moonlit-disable-artcnn")) return;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "ArtCNN", "ArtPreview.exe"));
            if (!File.Exists(path)) return;
            workerPath = path;
            var args = Environment.GetCommandLineArgs();
            bool verification = args.Any(arg => arg.EndsWith("-audit", StringComparison.Ordinal));
            Enabled = !verification || args.Contains("--moonlit-enable-artcnn");
        }

        public Texture Select(Texture original, string key, float magnification, Func<(byte[] image, byte[] patch, int x, int y)> read)
        {
            if (!Enabled || !Available || magnification < 2.65f) return original;
            int scale = magnification >= 4.5f && Fits(original, 4) ? 4 : 2;
            if (!Fits(original, scale)) return original;
            var id = (key, scale);
            if (images.TryGetValue(id, out var cached))
            {
                recent.Remove(id);
                recent.AddLast(id);
                return cached;
            }
            if (pending != null) return original;
            try
            {
                var input = read();
                var server = worker ?? (worker = StartWorker());
                pendingKey = id;
                pendingWidth = original.width * scale;
                pendingHeight = original.height * scale;
                int width = pendingWidth, height = pendingHeight;
                started = Time.realtimeSinceStartup;
                pending = Task.Run(() => Request(server, input, scale, width, height));
            }
            catch (Exception error) { Fail(error.Message); }
            return original;
        }

        static bool Fits(Texture source, int scale)
        {
            int maximum = SystemInfo.maxTextureSize;
            return source.width * scale <= maximum && source.height * scale <= maximum &&
                (long)source.width * source.height * scale * scale <= MaximumPixels;
        }

        Process StartWorker()
        {
            var process = Process.Start(new ProcessStartInfo
            {
                FileName = workerPath,
                Arguments = "worker",
                WorkingDirectory = Path.GetDirectoryName(workerPath),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true
            });
            return process ?? throw new IOException("Could not start ArtCNN.");
        }

        static byte[] Request(Process server, (byte[] image, byte[] patch, int x, int y) artwork, int scale, int width, int height)
        {
            var input = new BinaryWriter(server.StandardInput.BaseStream);
            var output = new BinaryReader(server.StandardOutput.BaseStream);
            input.Write(artwork.image.Length);
            input.Write(scale);
            input.Write(artwork.patch?.Length ?? 0);
            input.Write(artwork.x);
            input.Write(artwork.y);
            input.Write(artwork.image);
            if (artwork.patch != null) input.Write(artwork.patch);
            input.Flush();
            if (output.ReadInt32() != width || output.ReadInt32() != height)
                throw new InvalidDataException("Unexpected ArtCNN texture dimensions.");
            int bytes = checked(width * height * 4);
            byte[] result = output.ReadBytes(bytes);
            if (result.Length != bytes) throw new EndOfStreamException("Incomplete ArtCNN texture.");
            return result;
        }

        public bool Poll()
        {
            if (pending == null) return false;
            if (!pending.IsCompleted)
            {
                if (Time.realtimeSinceStartup - started > 30) Fail("Texture inference timed out.");
                return false;
            }
            Texture2D texture = null;
            try
            {
                byte[] rgba = pending.GetAwaiter().GetResult();
                texture = new Texture2D(pendingWidth, pendingHeight, TextureFormat.RGBA32, false, false)
                {
                    name = pendingKey.key, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                texture.LoadRawTextureData(rgba);
                texture.Apply(false, true);
                images.Add(pendingKey, texture);
                recent.AddLast(pendingKey);
                Completed++;
                return Enabled;
            }
            catch (Exception error)
            {
                if (texture != null) UnityEngine.Object.Destroy(texture);
                Fail(error.Message);
                return false;
            }
            finally { pending = null; }
        }

        public void Trim(HashSet<Texture> used)
        {
            long size = images.Values.Sum(image => (long)image.width * image.height * 4);
            for (var node = recent.First; node != null && size > CacheBytes;)
            {
                var next = node.Next;
                Texture2D texture = images[node.Value];
                if (!used.Contains(texture))
                {
                    size -= (long)texture.width * texture.height * 4;
                    images.Remove(node.Value);
                    recent.Remove(node);
                    UnityEngine.Object.Destroy(texture);
                }
                node = next;
            }
        }

        void Fail(string reason)
        {
            failed = true;
            StopWorker();
            Debug.LogWarning("ArtCNN inactive: " + reason);
        }

        void StopWorker()
        {
            Task<byte[]> abandoned = pending;
            pending = null;
            if (worker == null) return;
            try { if (!worker.HasExited) worker.Kill(); }
            catch (InvalidOperationException) { }
            finally
            {
                worker.Dispose();
                worker = null;
                if (abandoned != null)
                    _ = abandoned.ContinueWith(task => { _ = task.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            }
        }

        public void Dispose()
        {
            StopWorker();
            foreach (var image in images.Values) UnityEngine.Object.Destroy(image);
            images.Clear();
            recent.Clear();
        }
    }
}
