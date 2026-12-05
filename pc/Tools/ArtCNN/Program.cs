using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

bool worker = args is ["worker"];
if (!worker && args.Length != 2)
    throw new ArgumentException("Usage: ArtPreview <working directory> <short model name>");

string stage = worker ? AppContext.BaseDirectory : Path.GetFullPath(args[0]);
string modelName = worker ? "R8F64" : args[1];
string model = Path.Combine(worker ? stage : Path.Combine(AppContext.BaseDirectory, "..", "..", "..", ".."),
    "ArtCNN_" + modelName + ".onnx");
model = Path.GetFullPath(model);
using var options = new SessionOptions
{
    EnableMemoryPattern = false,
    ExecutionMode = ExecutionMode.ORT_SEQUENTIAL,
    GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL,
    InterOpNumThreads = 1,
    IntraOpNumThreads = 6
};
if (Environment.GetEnvironmentVariable("TSUKI_ART_PREVIEW_CPU") != "1") options.AppendExecutionProvider_DML(0);
using var network = new InferenceSession(model, options);
string inputName = network.InputMetadata.Keys.Single();
if (network.InputMetadata[inputName].ElementType != typeof(float))
    throw new InvalidDataException("The preview needs an FP32 ArtCNN model.");

if (worker)
{
    using var requests = new BinaryReader(Console.OpenStandardInput());
    using var replies = new BinaryWriter(Console.OpenStandardOutput());
    try
    {
        while (true)
        {
            int length = requests.ReadInt32();
            int scale = requests.ReadInt32();
            int patchLength = requests.ReadInt32();
            int patchX = requests.ReadInt32();
            int patchY = requests.ReadInt32();
            const int maxPngBytes = 64 * 1024 * 1024;
            if (length < 1 || length > maxPngBytes || patchLength < 0 || patchLength > maxPngBytes ||
                (scale != 2 && scale != 4))
                throw new InvalidDataException("Invalid ArtCNN request.");
            byte[] png = requests.ReadBytes(length);
            if (png.Length != length) throw new EndOfStreamException();
            var frame = ReadPng(png);
            if (patchLength > 0)
            {
                byte[] patch = requests.ReadBytes(patchLength);
                if (patch.Length != patchLength) throw new EndOfStreamException();
                ApplyFacePatch(frame, ReadPng(patch), patchX, patchY);
            }
            if ((long)frame.Width * frame.Height * scale * scale > 20_000_000)
                throw new InvalidDataException("ArtCNN output exceeds the texture budget.");
            for (int pass = 1; pass < scale; pass *= 2)
                frame = Upscale(network, inputName, frame, false);
            replies.Write(frame.Width);
            replies.Write(frame.Height);
            int stride = frame.Width * 4;
            for (int y = frame.Height - 1; y >= 0; y--)
                replies.Write(frame.Pixels, y * stride, stride);
            replies.Flush();
        }
    }
    catch (EndOfStreamException) { }
    return;
}

foreach (var (name, width, height, passes) in new[]
{
    ("BOY_A_00_00_N00", 275, 496, 2),
    ("IMG1512", 2106, 1266, 1)
})
{
    var frame = new Frame(width, height, File.ReadAllBytes(Path.Combine(stage, name + ".rgba")));
    for (int pass = 0; pass < passes; pass++)
    {
        frame = Upscale(network, inputName, frame, true);
        Console.WriteLine($"{modelName} {name} pass {pass + 1}: {frame.Width}x{frame.Height}");
    }
    File.WriteAllBytes(Path.Combine(stage, name + ".art-" + modelName.ToLowerInvariant() + ".rgba"), frame.Pixels);
}

static Frame ReadPng(byte[] bytes)
{
    using var stream = new MemoryStream(bytes, writable: false);
    using var image = new Bitmap(stream);
    var pixels = new byte[checked(image.Width * image.Height * 4)];
    var area = new Rectangle(0, 0, image.Width, image.Height);
    var buffer = image.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
    try
    {
        int stride = image.Width * 4;
        for (int row = 0; row < image.Height; row++)
            Marshal.Copy(IntPtr.Add(buffer.Scan0, row * buffer.Stride), pixels, row * stride, stride);
    }
    finally { image.UnlockBits(buffer); }
    for (int i = 0; i < pixels.Length; i += 4)
        (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
    return new Frame(image.Width, image.Height, pixels);
}

static void ApplyFacePatch(Frame basis, Frame patch, int x, int y)
{
    if (x < 0 || y < 0 || x > basis.Width - patch.Width || y > basis.Height - patch.Height)
        throw new InvalidDataException("Face patch exceeds the source PNG.");

    // The manifest uses Unity's bottom-left origin. The decoded PNG rows start at the top.
    int top = basis.Height - y - patch.Height;
    int patchStride = patch.Width * 4;
    for (int row = 0; row < patch.Height; row++)
        Buffer.BlockCopy(patch.Pixels, row * patchStride, basis.Pixels,
            ((top + row) * basis.Width + x) * 4, patchStride);
}

static Frame Upscale(InferenceSession network, string name, Frame input, bool logProgress)
{
    const int tileSize = 256;
    const int border = 32;
    const int step = tileSize - 2 * border;
    var luminance = new float[input.Width * input.Height];
    for (int i = 0; i < luminance.Length; i++)
    {
        int pixel = i * 4;
        luminance[i] = Luma(input.Pixels[pixel], input.Pixels[pixel + 1], input.Pixels[pixel + 2]);
    }
    var tile = new DenseTensor<float>(new[] {1, 1, tileSize, tileSize});
    var feed = new[] {NamedOnnxValue.CreateFromTensor(name, tile)};
    var output = new Frame(input.Width * 2, input.Height * 2, new byte[input.Pixels.Length * 4]);
    for (int top = 0; top < input.Height; top += step)
    {
        for (int left = 0; left < input.Width; left += step)
        {
            for (int y = 0; y < tileSize; y++)
            {
                int sourceY = Math.Clamp(top + y - border, 0, input.Height - 1);
                for (int x = 0; x < tileSize; x++)
                {
                    int sourceX = Math.Clamp(left + x - border, 0, input.Width - 1);
                    tile[0, 0, y, x] = luminance[sourceY * input.Width + sourceX];
                }
            }

            using var results = network.Run(feed);
            var doubled = results.Single().AsTensor<float>();
            if (!doubled.Dimensions.SequenceEqual(new[] {1, 1, 2 * tileSize, 2 * tileSize}))
                throw new InvalidDataException("Unexpected ArtCNN output size.");
            int right = Math.Min(input.Width, left + step) * 2;
            int bottom = Math.Min(input.Height, top + step) * 2;
            for (int y = top * 2; y < bottom; y++)
            {
                for (int x = left * 2; x < right; x++)
                {
                    var colors = input.Sample(x * .5f - .25f, y * .5f - .25f);
                    float resolved = doubled[0, 0, y - 2 * top + 2 * border, x - 2 * left + 2 * border];
                    float weight = Math.Clamp((colors.A - 208) / 47, 0, 1);
                    float change = 255 * (resolved - Luma(colors.R, colors.G, colors.B)) * weight;
                    int result = (y * output.Width + x) * 4;
                    output.Pixels[result] = ByteColor(colors.R + change);
                    output.Pixels[result + 1] = ByteColor(colors.G + change);
                    output.Pixels[result + 2] = ByteColor(colors.B + change);
                    output.Pixels[result + 3] = ByteColor(colors.A);
                }
            }
        }
        if (logProgress && input.Height > 500) Console.WriteLine($"Rows finished: {Math.Min(input.Height, top + step)}/{input.Height}");
    }
    return output;
}

static float Luma(float r, float g, float b) => (.2126f * r + .7152f * g + .0722f * b) / 255;
static byte ByteColor(float value) => (byte)Math.Clamp(MathF.Round(value), 0, 255);

sealed class Frame(int width, int height, byte[] pixels)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public byte[] Pixels { get; } = pixels.Length == (long)width * height * 4
        ? pixels : throw new InvalidDataException("Invalid RGBA byte count.");

    public (float R, float G, float B, float A) Sample(float x, float y)
    {
        int left = (int)MathF.Floor(x);
        int top = (int)MathF.Floor(y);
        float fx = x - left, fy = y - top;
        int x0 = Math.Clamp(left, 0, Width - 1) * 4;
        int x1 = Math.Clamp(left + 1, 0, Width - 1) * 4;
        int y0 = Math.Clamp(top, 0, Height - 1) * Width * 4;
        int y1 = Math.Clamp(top + 1, 0, Height - 1) * Width * 4;
        return (Read(0), Read(1), Read(2), Read(3));

        float Read(int channel)
        {
            float upper = Pixels[y0 + x0 + channel] * (1 - fx) + Pixels[y0 + x1 + channel] * fx;
            float lower = Pixels[y1 + x0 + channel] * (1 - fx) + Pixels[y1 + x1 + channel] * fx;
            return upper * (1 - fy) + lower * fy;
        }
    }
}
