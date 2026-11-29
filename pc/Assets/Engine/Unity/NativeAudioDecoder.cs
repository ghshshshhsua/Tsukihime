using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
namespace Moonlit.Unity
{
    // Decode the unchanged original stream only when the player requests it.
    // This cache is independent of saves and bounded; decoded AudioClips own
    // their samples, so completed cache files need not remain on disk forever.
    internal static class NativeAudioDecoder
    {
        sealed class Job
        {
            public Process process; public Task<string> stdout,stderr;
            public string temporary,target; public DateTime started;
        }
        static readonly Dictionary<string,Job> jobs=new Dictionary<string,Job>(StringComparer.OrdinalIgnoreCase);
        // Packed releases keep decoded audio in the private session directory,
        // which is removed at shutdown together with native movie files.
        static string cache=>GameFiles.IsPacked?GameFiles.CacheRoot:Path.Combine(Path.GetTempPath(),"MoonlitNativeAudio-v1");
        static string Quote(string value)
        {
            if(value.IndexOf('"')>=0)throw new ArgumentException("Invalid audio path");
            return "\""+value+"\"";
        }
        internal static IEnumerator Decode(string source,string decoder,Action<string> ready)
        {
            var file=new FileInfo(source);if(!file.Exists)throw new FileNotFoundException("Original audio stream missing",source);
            string identity=source+"|"+file.Length+"|"+file.LastWriteTimeUtc.Ticks;
            string key;using(var sha=SHA256.Create())key=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-","");
            Directory.CreateDirectory(cache);string target=Path.Combine(cache,key+".wav");
            if(File.Exists(target)&&new FileInfo(target).Length>44){File.SetLastWriteTimeUtc(target,DateTime.UtcNow);ready(target);yield break;}
            if(!jobs.TryGetValue(target,out var job))
            {
                if(!File.Exists(decoder))throw new FileNotFoundException("Original audio decoder missing",decoder);
                string temporary=Path.Combine(cache,key+"-"+Guid.NewGuid().ToString("N")+".wav.tmp");
                var start=new ProcessStartInfo(decoder,"-i -o "+Quote(temporary)+" "+Quote(source)){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,RedirectStandardOutput=true,RedirectStandardError=true};
                var process=Process.Start(start);
                job=new Job{process=process,stdout=process.StandardOutput.ReadToEndAsync(),stderr=process.StandardError.ReadToEndAsync(),temporary=temporary,target=target,started=DateTime.UtcNow};jobs.Add(target,job);
            }
            while(jobs.ContainsKey(target)&&!job.process.HasExited)
            {
                if((DateTime.UtcNow-job.started).TotalSeconds>120)
                {
                    jobs.Remove(target);
                    try{job.process.Kill();job.process.WaitForExit(2000);}
                    finally{job.process.Dispose();if(File.Exists(job.temporary))File.Delete(job.temporary);}
                    throw new IOException("Original audio decode timed out: "+source);
                }
                yield return null;
            }
            if(jobs.Remove(target))
            {
                try
                {
                    if(job.process.ExitCode!=0||!File.Exists(job.temporary)||new FileInfo(job.temporary).Length<=44)
                        throw new IOException("Original audio decode failed: "+source+" "+job.stderr.Result+" "+job.stdout.Result);
                    if(File.Exists(target))File.Delete(job.temporary);else File.Move(job.temporary,target);
                }
                finally{job.process.Dispose();if(File.Exists(job.temporary))File.Delete(job.temporary);}
            }
            if(!File.Exists(target))throw new IOException("Original audio cache was not created: "+source);
            ready(target);Trim(target);
        }
        internal static void Shutdown()
        {
            foreach(var job in jobs.Values)
            {
                try{if(!job.process.HasExited){job.process.Kill();job.process.WaitForExit(2000);}}
                catch(InvalidOperationException){}
                finally{job.process.Dispose();}
                try{if(File.Exists(job.temporary))File.Delete(job.temporary);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
            jobs.Clear();
        }
        static void Trim(string keep)
        {
            var files=new DirectoryInfo(cache).GetFiles("*.wav").OrderBy(f=>f.LastWriteTimeUtc).ToArray();long total=files.Sum(f=>f.Length);
            foreach(var file in files)
            {
                if(total<=512L*1024*1024)break;
                if(file.FullName==keep||jobs.ContainsKey(file.FullName))continue;
                try{long size=file.Length;file.Delete();total-=size;}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
    }
}
