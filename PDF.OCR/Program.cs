using System.Text.RegularExpressions;
using Docnet.Core;
using Docnet.Core.Models;
using Docnet.Core.Readers;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using SkiaSharp;
using Tesseract;

namespace PDF.OCR;

/// <summary>
/// Pretty console output with colors, progress indicators, and structured layout.
/// </summary>
internal static class UI
{
    private static readonly bool SupportsAnsi = !Console.IsOutputRedirected;
    private static readonly object Lock = new();

    public static void Banner()
    {
        if (!SupportsAnsi) return;
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine();
        Console.WriteLine("  ██████╗  █████╗ ██╗   ██╗ ██████╗ ██╗  ██╗███████╗██████╗ ████████╗██╗   ██╗");
        Console.WriteLine("  ██╔══██╗██╔══██╗██║   ██║██╔════╝ ██║  ██║██╔════╝██╔══██╗╚══██╔══╝╚██╗ ██╔╝");
        Console.WriteLine("  ██║  ██║███████║██║   ██║██║  ███╗███████║█████╗  ██████╔╝   ██║    ╚████╔╝ ");
        Console.WriteLine("  ██║  ██║██╔══██║██║   ██║██║   ██║██╔══██║██╔══╝  ██╔══██╗   ██║     ╚██╔╝  ");
        Console.WriteLine("  ██████╔╝██║  ██║╚██████╔╝╚██████╔╝██║  ██║███████╗██║  ██║   ██║      ██║   ");
        Console.WriteLine("  ╚═════╝ ╚═╝  ╚═╝ ╚═════╝  ╚═════╝ ╚═╝  ╚═╝╚══════╝╚═╝  ╚═╝   ╚═╝      ╚═╝   ");
        Console.ResetColor();
        Write("  Compress & make PDFs searchable\n\n", ConsoleColor.DarkGray);
    }

    public static void Header(string text)
    {
        Write($"\n  {text}\n", ConsoleColor.White);
        Write($"  {new string('─', text.Length)}\n", ConsoleColor.DarkGray);
    }

    public static void Info(string label, string value)
    {
        Write($"  {label,-12}", ConsoleColor.DarkGray);
        Write($"{value}\n", ConsoleColor.White);
    }

    public static void Success(string text) => Write($"  ✓ {text}\n", ConsoleColor.Green);
    public static void Warning(string text) => Write($"  ⚠ {text}\n", ConsoleColor.Yellow);
    public static void Error(string text) => Write($"  ✗ {text}\n", ConsoleColor.Red);

    public static void PageStart(int current, int total, string status)
    {
        lock (Lock)
        {
            var pct = (double)current / total;
            var barWidth = 20;
            var filled = (int)(pct * barWidth);
            var bar = new string('█', filled) + new string('░', barWidth - filled);

            Write($"\r  ", ConsoleColor.DarkGray);
            Write($"[{bar}]", ConsoleColor.Cyan);
            Write($" {current,3}/{total} ", ConsoleColor.White);
            Write($"│ ", ConsoleColor.DarkGray);
            Write(status, ConsoleColor.Gray);
            // Clear rest of line
            Console.Write(new string(' ', Math.Max(0, Console.WindowWidth - Console.CursorLeft - 1)));
        }
    }

    public static void PageDetail(string text, ConsoleColor color = ConsoleColor.DarkYellow)
    {
        lock (Lock)
        {
            Write(text, color);
        }
    }

    public static void PageDone(int current, int total, PageResult result)
    {
        lock (Lock)
        {
            var pct = (double)current / total;
            var barWidth = 20;
            var filled = (int)(pct * barWidth);
            var bar = new string('█', filled) + new string('░', barWidth - filled);

            Console.Write('\r');
            Write($"  [{bar}]", ConsoleColor.Cyan);
            Write($" {current,3}/{total} ", ConsoleColor.White);
            Write($"│ ", ConsoleColor.DarkGray);

            // Page number
            Write($"Page {current,-4}", ConsoleColor.White);

            // Orientation
            if (result.Rotated != null)
                Write($" ↻{result.Rotated}° ", ConsoleColor.Yellow);

            // Deskew
            if (result.DeskewAngle != null)
                Write($" ⟳{result.DeskewAngle:+0.0;-0.0}° ", ConsoleColor.DarkYellow);

            // Words & confidence
            Write($" {result.WordCount,5} words ", ConsoleColor.Gray);
            var confColor = result.Confidence switch
            {
                >= 0.90f => ConsoleColor.Green,
                >= 0.70f => ConsoleColor.Yellow,
                _ => ConsoleColor.Red
            };
            Write($"{result.Confidence:P0}", confColor);

            // Clear rest of line
            var remaining = Math.Max(0, Console.WindowWidth - Console.CursorLeft - 1);
            Console.Write(new string(' ', remaining));
            Console.WriteLine();
        }
    }

    public static void Summary(long inputSize, long outputSize, string inputPath, string outputPath, TimeSpan elapsed)
    {
        var ratio = (double)outputSize / inputSize;
        var saved = inputSize - outputSize;

        Header("Results");
        Info("Input", $"{FormatSize(inputSize),10}  {inputPath}");
        Info("Output", $"{FormatSize(outputSize),10}  {outputPath}");
        Console.WriteLine();

        Write("  ", ConsoleColor.DarkGray);
        Write($"Compressed to {ratio:P1}", ratio < 0.5 ? ConsoleColor.Green : ConsoleColor.Yellow);
        Write($" │ ", ConsoleColor.DarkGray);
        Write($"Saved {FormatSize(saved)}", ConsoleColor.Cyan);
        Write($" │ ", ConsoleColor.DarkGray);
        Write($"{elapsed.TotalSeconds:F1}s\n", ConsoleColor.Gray);
        Console.WriteLine();
    }

    public static void DownloadProgress(string name, long current, long total)
    {
        if (total <= 0) return;
        var pct = (double)current / total;
        var barWidth = 20;
        var filled = (int)(pct * barWidth);
        var bar = new string('█', filled) + new string('░', barWidth - filled);

        Console.Write('\r');
        Write($"  Downloading {name}: ", ConsoleColor.Gray);
        Write($"[{bar}] {pct:P0}", ConsoleColor.Cyan);
        var remaining = Math.Max(0, Console.WindowWidth - Console.CursorLeft - 1);
        Console.Write(new string(' ', remaining));

        if (current >= total)
            Console.WriteLine();
    }

    private static void Write(string text, ConsoleColor color)
    {
        if (SupportsAnsi)
        {
            var prev = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.Write(text);
            Console.ForegroundColor = prev;
        }
        else
        {
            Console.Write(text);
        }
    }

    public static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
        _ => $"{bytes / (1024.0 * 1024.0):F1} MB"
    };
}

/// <summary>
/// Result data from processing a single page, used for pretty output.
/// </summary>
internal sealed record PageResult(
    int? Rotated,
    float? DeskewAngle,
    int WordCount,
    float Confidence);

/// <summary>
/// Console application that compresses PDFs and makes them searchable by:
/// 1. Rendering each page to an image via PDFium (Docnet.Core)
/// 2. Auto-detecting and correcting page orientation via Tesseract OSD
/// 3. Running OCR to extract word text and bounding boxes (HOCR)
/// 4. Building a new PDF with JPEG-compressed images and an invisible text overlay
/// </summary>
public static class Program
{
    /// <summary>
    /// Entry point. Parses CLI arguments, validates inputs, and orchestrates PDF processing.
    /// Returns 0 on success, 1 on error.
    /// </summary>
    public static int Main(string[] args)
    {
        UI.Banner();

        var config = ParseArguments(args);
        if (config is null) return 1;

        if (!File.Exists(config.InputPath))
        {
            UI.Error($"Input file not found: {config.InputPath}");
            return 1;
        }

        var tessDataDir = Path.Combine(config.TessDataPath, "tessdata");
        Directory.CreateDirectory(tessDataDir);

        if (!EnsureTrainedData(tessDataDir, config.Language) ||
            !EnsureTrainedData(tessDataDir, "osd"))
            return 1;

        try
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();

            if (IsImageFile(config.InputPath))
                MakeSearchablePdfFromImages(config);
            else
                MakeSearchablePdf(config);

            sw.Stop();

            var inputSize = new FileInfo(config.InputPath).Length;
            var outputSize = new FileInfo(config.OutputPath).Length;
            UI.Summary(inputSize, outputSize, config.InputPath, config.OutputPath, sw.Elapsed);
            return 0;
        }
        catch (Exception ex)
        {
            UI.Error(ex.Message);
            if (ex.InnerException != null)
                UI.Error($"  Inner: {ex.InnerException.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Supported image file extensions for direct image-to-PDF OCR.
    /// </summary>
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tiff", ".tif"
    };

    /// <summary>
    /// Returns true if the file extension indicates an image (not a PDF).
    /// </summary>
    private static bool IsImageFile(string path)
        => ImageExtensions.Contains(Path.GetExtension(path));

    /// <summary>
    /// Orchestrates the full pipeline: opens the source PDF, processes each page
    /// (render → detect orientation → rotate → OCR → create output page), and saves the result.
    /// </summary>
    private static void MakeSearchablePdf(AppConfig config)
    {
        // Enable Windows system fonts (Arial, Times New Roman, etc.)
        if (OperatingSystem.IsWindows())
            GlobalFontSettings.UseWindowsFontsUnderWindows = true;

        var scaleFactor = config.Dpi / 72.0;

        var tessDataDir = Path.Combine(config.TessDataPath, "tessdata");

        // Suppress Tesseract/Leptonica warning messages that clutter the console
        Environment.SetEnvironmentVariable("OMP_THREAD_LIMIT", "1");
        using var engine = new TesseractEngine(tessDataDir, config.Language, EngineMode.Default);
        engine.SetVariable("debug_file", OperatingSystem.IsWindows() ? "NUL" : "/dev/null");
        using var outputDoc = new PdfDocument();
        outputDoc.Info.Title = Path.GetFileNameWithoutExtension(config.InputPath);
        outputDoc.Info.Creator = "PDF.OCR";

        using var docReader = DocLib.Instance.GetDocReader(
            config.InputPath, new PageDimensions(scaleFactor));

        var pageCount = docReader.GetPageCount();
        UI.Header($"Processing {pageCount} page(s)");
        UI.Info("DPI", config.Dpi.ToString());
        UI.Info("Quality", $"{config.JpegQuality}%");
        UI.Info("Language", config.Language);
        Console.WriteLine();

        for (var i = 0; i < pageCount; i++)
        {
            UI.PageStart(i + 1, pageCount, "Rendering...");
            var result = ProcessPage(docReader, i, scaleFactor, config, engine, outputDoc);
            UI.PageDone(i + 1, pageCount, result);
        }

        UI.PageStart(pageCount, pageCount, "Saving PDF...");
        outputDoc.Save(config.OutputPath);
        Console.WriteLine();
    }

    /// <summary>
    /// Processes a single PDF page: renders to image, detects and corrects orientation,
    /// runs OCR with HOCR output, then creates an output page with a compressed JPEG
    /// background and an invisible searchable text layer.
    /// </summary>
    private static PageResult ProcessPage(
        IDocReader docReader, int pageIndex, double scaleFactor,
        AppConfig config, TesseractEngine engine, PdfDocument outputDoc)
    {
        using var pageReader = docReader.GetPageReader(pageIndex);
        var imgWidth = pageReader.GetPageWidth();
        var imgHeight = pageReader.GetPageHeight();
        var rawBytes = pageReader.GetImage();

        if (rawBytes == null || rawBytes.Length == 0)
        {
            var blankPage = outputDoc.AddPage();
            blankPage.Width = 612;
            blankPage.Height = 792;
            return new PageResult(null, null, 0, 0);
        }

        // Convert raw BGRA pixels to SKBitmap
        using var skBitmap = new SKBitmap(imgWidth, imgHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        var pinnedHandle = System.Runtime.InteropServices.GCHandle.Alloc(rawBytes, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            skBitmap.InstallPixels(skBitmap.Info, pinnedHandle.AddrOfPinnedObject(), imgWidth * 4);
        }
        finally
        {
            pinnedHandle.Free();
        }

        // Detect page orientation and decide whether to rotate.
        // Strategy: if OSD suggests rotation, compare OCR confidence on both
        // orientations and only rotate if it genuinely improves results.
        var correctionDegrees = DetectRotation(skBitmap, engine);
        SKBitmap? rotatedBitmap = null;
        var finalBitmap = skBitmap;
        int? appliedRotation = null;

        if (correctionDegrees != 0)
        {
            rotatedBitmap = RotateBitmap(skBitmap, correctionDegrees);

            // Compare OCR confidence: original vs rotated
            var origConf = QuickOcrConfidence(skBitmap, engine);
            var rotConf = QuickOcrConfidence(rotatedBitmap, engine);

            if (rotConf > origConf + 0.05f) // rotated must be meaningfully better (5%+)
            {
                finalBitmap = rotatedBitmap;
                appliedRotation = correctionDegrees;
            }
            else
            {
                // Keep original — rotation didn't help
                rotatedBitmap.Dispose();
                rotatedBitmap = null;
            }
        }

        // Deskew: detect and correct slight scan skew using Leptonica
        SKBitmap? deskewedBitmap = null;
        float? appliedDeskew = null;
        var skewAngle = DetectSkewAngle(finalBitmap);
        if (Math.Abs(skewAngle) > 0.1f)
        {
            deskewedBitmap = DeskewBitmap(finalBitmap, skewAngle);
            finalBitmap = deskewedBitmap;
            appliedDeskew = skewAngle;
        }

        try
        {
            var finalWidth = finalBitmap.Width;
            var finalHeight = finalBitmap.Height;

            // JPEG for PDF embedding (compressed)
            using var jpegData = finalBitmap.Encode(SKEncodedImageFormat.Jpeg, config.JpegQuality);
            var jpegBytes = jpegData.ToArray();

            // PNG for OCR input (lossless for better accuracy)
            using var pngData = finalBitmap.Encode(SKEncodedImageFormat.Png, 100);
            var pngBytes = pngData.ToArray();

            // Run OCR and extract word positions via HOCR
            List<OcrWord> words;
            float confidence;
            using (var pix = Pix.LoadFromMemory(pngBytes))
            using (var ocrPage = engine.Process(pix))
            {
                var hocr = ocrPage.GetHOCRText(0);
                words = ParseHocr(hocr);
                confidence = ocrPage.GetMeanConfidence();
            }

            // Create PDF page at corrected dimensions (points)
            var pageWidthPt = finalWidth / scaleFactor;
            var pageHeightPt = finalHeight / scaleFactor;
            var pdfPage = outputDoc.AddPage();
            pdfPage.Width = pageWidthPt;
            pdfPage.Height = pageHeightPt;

            using var gfx = XGraphics.FromPdfPage(pdfPage);

            // Draw text layer FIRST (behind the image) — standard OCR PDF technique.
            // Text is visually hidden behind the image but remains in the PDF
            // content stream for search and text selection.
            if (words.Count > 0)
                DrawTextOverlay(gfx, words, finalWidth, finalHeight, pageWidthPt, pageHeightPt);

            // Draw compressed JPEG on top of text layer
            using var imgStream = new MemoryStream(jpegBytes);
            var xImage = XImage.FromStream(imgStream);
            gfx.DrawImage(xImage, 0, 0, pageWidthPt, pageHeightPt);

            return new PageResult(appliedRotation, appliedDeskew, words.Count, confidence);
        }
        finally
        {
            deskewedBitmap?.Dispose();
            rotatedBitmap?.Dispose();
        }
    }

    /// <summary>
    /// Orchestrates the image-to-PDF pipeline: loads image(s) via SkiaSharp,
    /// processes each through orient → deskew → OCR → PDF page, and saves the result.
    /// Supports multi-frame TIFF files.
    /// </summary>
    private static void MakeSearchablePdfFromImages(AppConfig config)
    {
        if (OperatingSystem.IsWindows())
            GlobalFontSettings.UseWindowsFontsUnderWindows = true;

        var tessDataDir = Path.Combine(config.TessDataPath, "tessdata");

        Environment.SetEnvironmentVariable("OMP_THREAD_LIMIT", "1");
        using var engine = new TesseractEngine(tessDataDir, config.Language, EngineMode.Default);
        engine.SetVariable("debug_file", OperatingSystem.IsWindows() ? "NUL" : "/dev/null");
        using var outputDoc = new PdfDocument();
        outputDoc.Info.Title = Path.GetFileNameWithoutExtension(config.InputPath);
        outputDoc.Info.Creator = "PDF.OCR";

        // Load all frames (supports multi-page TIFF)
        var bitmaps = LoadImageFrames(config.InputPath);
        var pageCount = bitmaps.Count;

        UI.Header($"Processing {pageCount} image(s)");
        UI.Info("Source", Path.GetFileName(config.InputPath));
        UI.Info("Quality", $"{config.JpegQuality}%");
        UI.Info("Language", config.Language);
        Console.WriteLine();

        try
        {
            for (var i = 0; i < pageCount; i++)
            {
                UI.PageStart(i + 1, pageCount, "Processing...");
                var result = ProcessImagePage(bitmaps[i], config, engine, outputDoc);
                UI.PageDone(i + 1, pageCount, result);
            }
        }
        finally
        {
            foreach (var bmp in bitmaps)
                bmp.Dispose();
        }

        UI.PageStart(pageCount, pageCount, "Saving PDF...");
        outputDoc.Save(config.OutputPath);
        Console.WriteLine();
    }

    /// <summary>
    /// Loads all frames from an image file. For multi-page TIFF, returns one bitmap per frame.
    /// For all other formats, returns a single-element list.
    /// </summary>
    private static List<SKBitmap> LoadImageFrames(string path)
    {
        var frames = new List<SKBitmap>();
        using var stream = File.OpenRead(path);
        using var codec = SKCodec.Create(stream);

        if (codec == null)
            throw new InvalidOperationException($"Could not decode image: {path}");

        var frameCount = codec.FrameCount;
        if (frameCount <= 1)
        {
            // Single-frame image
            stream.Position = 0;
            var bmp = SKBitmap.Decode(stream);
            if (bmp == null)
                throw new InvalidOperationException($"Could not decode image: {path}");
            frames.Add(bmp);
        }
        else
        {
            // Multi-frame (TIFF)
            for (var i = 0; i < frameCount; i++)
            {
                var info = new SKImageInfo(codec.Info.Width, codec.Info.Height);
                var bmp = new SKBitmap(info);
                var opts = new SKCodecOptions(i);
                codec.GetPixels(info, bmp.GetPixels(), opts);
                frames.Add(bmp);
            }
        }

        return frames;
    }

    /// <summary>
    /// Processes a single image (already loaded as SKBitmap): detects orientation,
    /// deskews, runs OCR, and adds a page to the output PDF.
    /// </summary>
    private static PageResult ProcessImagePage(
        SKBitmap sourceBitmap, AppConfig config, TesseractEngine engine, PdfDocument outputDoc)
    {
        // Detect page orientation and decide whether to rotate.
        var correctionDegrees = DetectRotation(sourceBitmap, engine);
        SKBitmap? rotatedBitmap = null;
        var finalBitmap = sourceBitmap;
        int? appliedRotation = null;

        if (correctionDegrees != 0)
        {
            rotatedBitmap = RotateBitmap(sourceBitmap, correctionDegrees);

            var origConf = QuickOcrConfidence(sourceBitmap, engine);
            var rotConf = QuickOcrConfidence(rotatedBitmap, engine);

            if (rotConf > origConf + 0.05f)
            {
                finalBitmap = rotatedBitmap;
                appliedRotation = correctionDegrees;
            }
            else
            {
                rotatedBitmap.Dispose();
                rotatedBitmap = null;
            }
        }

        // Deskew
        SKBitmap? deskewedBitmap = null;
        float? appliedDeskew = null;
        var skewAngle = DetectSkewAngle(finalBitmap);
        if (Math.Abs(skewAngle) > 0.1f)
        {
            deskewedBitmap = DeskewBitmap(finalBitmap, skewAngle);
            finalBitmap = deskewedBitmap;
            appliedDeskew = skewAngle;
        }

        try
        {
            var finalWidth = finalBitmap.Width;
            var finalHeight = finalBitmap.Height;

            // JPEG for PDF embedding
            using var jpegData = finalBitmap.Encode(SKEncodedImageFormat.Jpeg, config.JpegQuality);
            var jpegBytes = jpegData.ToArray();

            // PNG for OCR input
            using var pngData = finalBitmap.Encode(SKEncodedImageFormat.Png, 100);
            var pngBytes = pngData.ToArray();

            // Run OCR
            List<OcrWord> words;
            float confidence;
            using (var pix = Pix.LoadFromMemory(pngBytes))
            using (var ocrPage = engine.Process(pix))
            {
                var hocr = ocrPage.GetHOCRText(0);
                words = ParseHocr(hocr);
                confidence = ocrPage.GetMeanConfidence();
            }

            // Use image native DPI or fall back to config DPI
            var scaleFactor = config.Dpi / 72.0;
            var pageWidthPt = finalWidth / scaleFactor;
            var pageHeightPt = finalHeight / scaleFactor;
            var pdfPage = outputDoc.AddPage();
            pdfPage.Width = pageWidthPt;
            pdfPage.Height = pageHeightPt;

            using var gfx = XGraphics.FromPdfPage(pdfPage);

            if (words.Count > 0)
                DrawTextOverlay(gfx, words, finalWidth, finalHeight, pageWidthPt, pageHeightPt);

            using var imgStream = new MemoryStream(jpegBytes);
            var xImage = XImage.FromStream(imgStream);
            gfx.DrawImage(xImage, 0, 0, pageWidthPt, pageHeightPt);

            return new PageResult(appliedRotation, appliedDeskew, words.Count, confidence);
        }
        finally
        {
            deskewedBitmap?.Dispose();
            rotatedBitmap?.Dispose();
        }
    }

    /// <summary>
    /// Runs a fast OCR pass on the bitmap and returns the mean confidence (0.0–1.0).
    /// Used to compare orientation candidates before committing to a rotation.
    /// </summary>
    private static float QuickOcrConfidence(SKBitmap bitmap, TesseractEngine engine)
    {
        using var pngData = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var pngBytes = pngData.ToArray();

        try
        {
            using var pix = Pix.LoadFromMemory(pngBytes);
            using var page = engine.Process(pix);
            return page.GetMeanConfidence();
        }
        catch
        {
            return 0f;
        }
    }

    /// <summary>
    /// Uses Tesseract OSD (Orientation and Script Detection) to determine how many
    /// clockwise degrees the page needs to be rotated to correct its orientation.
    /// Requires osd.traineddata in the tessdata folder.
    /// Returns 0, 90, 180, or 270.
    /// </summary>
    private static int DetectRotation(SKBitmap bitmap, TesseractEngine engine)
    {
        // Encode to PNG for Tesseract OSD analysis
        using var pngData = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var pngBytes = pngData.ToArray();

        try
        {
            using var pix = Pix.LoadFromMemory(pngBytes);
            using var osdPage = engine.Process(pix, PageSegMode.OsdOnly);
            osdPage.DetectBestOrientation(out int detectedDegrees, out float confidence);

            if (confidence < 1.0f || detectedDegrees == 0)
                return 0;

            // detectedDegrees is how much the page is rotated clockwise.
            // To correct, rotate by (360 - detected) degrees clockwise.
            var correction = (360 - detectedDegrees) % 360;
            return correction;
        }
        catch
        {
            // OSD may fail on blank or very low-content pages — skip rotation
            return 0;
        }
    }

    /// <summary>
    /// Rotates an SKBitmap by the specified clockwise degrees (90, 180, or 270).
    /// Returns a new bitmap; the caller is responsible for disposing it.
    /// </summary>
    private static SKBitmap RotateBitmap(SKBitmap source, int degrees)
    {
        var isRightAngle = degrees == 90 || degrees == 270;
        var newWidth = isRightAngle ? source.Height : source.Width;
        var newHeight = isRightAngle ? source.Width : source.Height;

        var rotated = new SKBitmap(newWidth, newHeight, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(rotated);

        canvas.Translate(newWidth / 2f, newHeight / 2f);
        canvas.RotateDegrees(degrees);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        canvas.DrawBitmap(source, 0, 0);

        return rotated;
    }

    /// <summary>
    /// Detects the skew angle of a page image using Leptonica's deskew algorithm.
    /// Returns the angle in degrees that the image needs to be rotated to straighten it.
    /// Returns 0 if detection fails or the angle is negligible.
    /// </summary>
    private static float DetectSkewAngle(SKBitmap bitmap)
    {
        using var pngData = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var pngBytes = pngData.ToArray();

        try
        {
            using var pix = Pix.LoadFromMemory(pngBytes);

            // Use fine-grained sweep for accurate skew detection:
            //   range ±10°, delta 0.05° for sub-degree precision
            var sweep = new ScewSweep(range: 10f, delta: 0.05f);
            using var deskewed = pix.Deskew(sweep, Pix.DefaultBinarySearchReduction, Pix.DefaultBinaryThreshold, out var scew);

            // Confidence ~1.0+ is typical for scanned documents
            if (scew.Confidence < 0.5f)
                return 0f;

            return scew.Angle;
        }
        catch
        {
            return 0f;
        }
    }

    /// <summary>
    /// Rotates a color bitmap by a small arbitrary angle (in degrees) to correct scan skew.
    /// Uses SkiaSharp canvas rotation with white background fill for exposed corners.
    /// Returns a new bitmap; the caller is responsible for disposing it.
    /// </summary>
    private static SKBitmap DeskewBitmap(SKBitmap source, float angleDegrees)
    {
        var result = new SKBitmap(source.Width, source.Height, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(result);

        canvas.Clear(SKColors.White);
        canvas.Translate(source.Width / 2f, source.Height / 2f);
        canvas.RotateDegrees(angleDegrees); // Leptonica angle is CCW from horizontal; SkiaSharp CW=positive
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        canvas.DrawBitmap(source, 0, 0);

        return result;
    }

    /// <summary>
    /// Draws invisible OCR text behind the page image. Each word is positioned at its
    /// HOCR bounding box, scaled from image pixels to PDF points. The text is drawn
    /// first, then the JPEG image is layered on top — standard searchable-PDF technique.
    /// </summary>
    private static void DrawTextOverlay(
        XGraphics gfx, List<OcrWord> words,
        int imgWidth, int imgHeight,
        double pageWidthPt, double pageHeightPt)
    {
        var scaleX = pageWidthPt / imgWidth;
        var scaleY = pageHeightPt / imgHeight;

        // Solid black text drawn behind the image layer — invisible to the eye
        // but present in the PDF content stream for search/selection
        var brush = XBrushes.Black;

        foreach (var word in words)
        {
            var x = word.X1 * scaleX;
            var y = word.Y1 * scaleY;
            var w = (word.X2 - word.X1) * scaleX;
            var h = (word.Y2 - word.Y1) * scaleY;

            if (h < 1 || w < 1) continue;

            var fontSize = Math.Max(1, h * 0.80);

            try
            {
                var font = new XFont("Arial", fontSize, XFontStyleEx.Regular);
                gfx.DrawString(word.Text, font, brush,
                    new XRect(x, y, w, h), XStringFormats.CenterLeft);
            }
            catch (Exception ex)
            {
                Console.Error.Write($"[font error: {ex.Message}] ");
                break;
            }
        }
    }

    /// <summary>
    /// Parses Tesseract HOCR output to extract individual words and their bounding boxes.
    /// Uses regex rather than XML parsing because HOCR may contain malformed HTML entities.
    /// </summary>
    private static List<OcrWord> ParseHocr(string? hocr)
    {
        var words = new List<OcrWord>();
        if (string.IsNullOrWhiteSpace(hocr)) return words;

        // Regex is more robust than XML parsing — HOCR may contain HTML entities
        var wordPattern = new Regex(
            @"<span[^>]+class=['""]ocrx_word['""][^>]+title=['""]([^'""]+)['""][^>]*>([^<]+)</span>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        var bboxPattern = new Regex(
            @"bbox\s+(\d+)\s+(\d+)\s+(\d+)\s+(\d+)",
            RegexOptions.Compiled);

        foreach (Match wordMatch in wordPattern.Matches(hocr))
        {
            var title = wordMatch.Groups[1].Value;
            var text = wordMatch.Groups[2].Value.Trim();

            if (string.IsNullOrEmpty(text)) continue;

            var bboxMatch = bboxPattern.Match(title);
            if (!bboxMatch.Success) continue;

            words.Add(new OcrWord(
                text,
                int.Parse(bboxMatch.Groups[1].Value),
                int.Parse(bboxMatch.Groups[2].Value),
                int.Parse(bboxMatch.Groups[3].Value),
                int.Parse(bboxMatch.Groups[4].Value)));
        }

        return words;
    }

    /// <summary>
    /// Parses command-line arguments into an <see cref="AppConfig"/>.
    /// Returns null (and prints usage) if arguments are invalid.
    /// </summary>
    private static AppConfig? ParseArguments(string[] args)
    {
        if (args.Length < 1)
        {
            PrintUsage();
            return null;
        }

        var inputPath = Path.GetFullPath(args[0]);
        string? outputPath = null;
        var dpi = 300;
        var jpegQuality = 75;
        string? tessDataPath = null;
        var language = "eng";

        var i = 1;
        while (i < args.Length)
        {
            switch (args[i])
            {
                case "--dpi" when i + 1 < args.Length:
                    dpi = int.Parse(args[++i]);
                    break;
                case "--quality" when i + 1 < args.Length:
                    jpegQuality = Math.Clamp(int.Parse(args[++i]), 1, 100);
                    break;
                case "--tessdata" when i + 1 < args.Length:
                    tessDataPath = args[++i];
                    break;
                case "--lang" when i + 1 < args.Length:
                    language = args[++i];
                    break;
                default:
                    if (outputPath == null && !args[i].StartsWith("--"))
                        outputPath = Path.GetFullPath(args[i]);
                    else
                    {
                        Console.Error.WriteLine($"Unknown argument: {args[i]}");
                        PrintUsage();
                        return null;
                    }
                    break;
            }
            i++;
        }

        outputPath ??= DefaultOutputPath(inputPath);
        tessDataPath ??= ResolveTessDataPath();

        return new AppConfig(inputPath, outputPath, dpi, jpegQuality, tessDataPath, language);
    }

    /// <summary>
    /// Resolves the parent directory containing the 'tessdata' folder by checking:
    /// 1. TESSDATA_PREFIX environment variable
    /// 2. Application base directory (next to the executable)
    /// 3. Current working directory
    /// </summary>
    private static string ResolveTessDataPath()
    {
        // 1. TESSDATA_PREFIX environment variable
        var envPath = Environment.GetEnvironmentVariable("TESSDATA_PREFIX");
        if (!string.IsNullOrEmpty(envPath) && Directory.Exists(Path.Combine(envPath, "tessdata")))
            return envPath;

        // 2. Next to executable
        var exeDir = AppContext.BaseDirectory;
        if (Directory.Exists(Path.Combine(exeDir, "tessdata")))
            return exeDir;

        // 3. Current working directory
        var cwd = Directory.GetCurrentDirectory();
        if (Directory.Exists(Path.Combine(cwd, "tessdata")))
            return cwd;

        // Fallback — will produce a helpful error later
        return exeDir;
    }

    private const string TessDataBaseUrl = "https://github.com/tesseract-ocr/tessdata_fast/raw/main/";

    /// <summary>
    /// Checks if a trained data file exists in the tessdata folder. If missing, downloads it
    /// automatically from the tessdata_fast GitHub repository.
    /// Returns true on success, false if the download fails.
    /// </summary>
    private static bool EnsureTrainedData(string tessDataDir, string name)
    {
        var filePath = Path.Combine(tessDataDir, $"{name}.traineddata");
        if (File.Exists(filePath))
            return true;

        var url = $"{TessDataBaseUrl}{name}.traineddata";

        try
        {
            using var httpClient = new HttpClient();
            httpClient.Timeout = TimeSpan.FromMinutes(5);

            using var response = httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1;
            using var contentStream = response.Content.ReadAsStreamAsync().GetAwaiter().GetResult();
            using var fs = File.Create(filePath);

            var buffer = new byte[81920];
            long downloaded = 0;
            int bytesRead;
            while ((bytesRead = contentStream.Read(buffer, 0, buffer.Length)) > 0)
            {
                fs.Write(buffer, 0, bytesRead);
                downloaded += bytesRead;
                if (totalBytes > 0)
                    UI.DownloadProgress($"{name}.traineddata", downloaded, totalBytes);
            }

            var size = new FileInfo(filePath).Length;
            UI.Success($"Downloaded {name}.traineddata ({FormatSize(size)})");
            return true;
        }
        catch (Exception ex)
        {
            UI.Error($"Download failed: {name}.traineddata — {ex.Message}");
            UI.Info("URL", url);
            UI.Info("Manual", $"Place {name}.traineddata in: {tessDataDir}");

            // Clean up partial download
            if (File.Exists(filePath))
                try { File.Delete(filePath); } catch { /* ignore */ }

            return false;
        }
    }

    /// <summary>
    /// Generates a default output path by appending '_searchable' to the input filename.
    /// Example: scan.pdf → scan_searchable.pdf
    /// </summary>
    private static string DefaultOutputPath(string inputPath)
    {
        var dir = Path.GetDirectoryName(inputPath) ?? ".";
        var name = Path.GetFileNameWithoutExtension(inputPath);
        return Path.Combine(dir, $"{name}_searchable.pdf");
    }

    /// <summary>Formats a byte count as a human-readable string (B, KB, or MB).</summary>
    private static string FormatSize(long bytes) => UI.FormatSize(bytes);

    /// <summary>Prints CLI usage instructions to stdout.</summary>
    private static void PrintUsage()
    {
        Console.WriteLine("""
            PDF.OCR - Compress and make PDFs/images searchable using OCR

            Usage:
              PDF.OCR <input> [output.pdf] [options]

            Supported input formats:
              PDF:    .pdf
              Images: .jpg .jpeg .png .bmp .gif .webp .tiff .tif

            Options:
              --dpi <value>        Render DPI (default: 300)
              --quality <value>    JPEG compression quality 1-100 (default: 75)
              --tessdata <path>    Parent path containing 'tessdata' folder
              --lang <code>        OCR language code (default: eng)

            Examples:
              PDF.OCR scan.pdf
              PDF.OCR scan.pdf output.pdf --dpi 200 --quality 60
              PDF.OCR photo.jpg
              PDF.OCR document.tiff output.pdf --lang deu
              PDF.OCR scan.pdf --tessdata C:\tessdata

            Libraries (all permissive licenses):
              Docnet.Core    (MIT)        - PDF rendering via PDFium
              Tesseract      (Apache 2.0) - OCR engine
              PDFsharp       (MIT)        - PDF creation
              SkiaSharp      (MIT)        - Image processing
            """);
    }
}

/// <summary>
/// Represents a single word extracted from Tesseract HOCR output,
/// with its bounding box in image pixel coordinates.
/// </summary>
internal sealed record OcrWord(string Text, int X1, int Y1, int X2, int Y2);

/// <summary>
/// Immutable configuration parsed from command-line arguments.
/// </summary>
/// <param name="InputPath">Absolute path to the source PDF.</param>
/// <param name="OutputPath">Absolute path for the output searchable PDF.</param>
/// <param name="Dpi">Render resolution for page images (default 300).</param>
/// <param name="JpegQuality">JPEG compression quality 1–100 (default 75).</param>
/// <param name="TessDataPath">Parent directory containing the 'tessdata' folder.</param>
/// <param name="Language">Tesseract language code, e.g. 'eng', 'deu' (default 'eng').</param>
internal sealed record AppConfig(
    string InputPath,
    string OutputPath,
    int Dpi,
    int JpegQuality,
    string TessDataPath,
    string Language);
