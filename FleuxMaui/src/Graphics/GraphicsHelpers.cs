using System.IO;
using SkiaSharp;

namespace System.Drawing.Imaging
{
    public class ImageAttributes
    {
        ColorMatrix cm;
        public void SetColorMatrix(ColorMatrix cm)
        {
            this.cm = cm;
        }
        public ColorMatrix GetColorMatrix()
        {
            return cm;
        }
    }
    public class ColorMatrix
    {
        float[][] matrix;
        public float[][] Matrix{
            get{ return matrix; }
        }
        public ColorMatrix(float[][] matrix)
        {
            this.matrix = matrix;
        }
    }

}

    
namespace System.Drawing
{

    public enum GraphicsUnit
    {
        Pixel,
    }

    public static class ColorHelper
    {
        public static SKColor ToSKColor(this Color c)
        {
            return new SKColor(c.R, c.G, c.B, c.A);
        }

        public static Color ToSDColor(this SKColor c)
        {
            return Color.FromArgb(c.Alpha, c.Red, c.Green, c.Blue);
        }

        public static Color Invert(this Color c)
        {
            return Color.FromArgb(c.A, (byte)(255 - c.R), (byte)(255 - c.G), (byte)(255 - c.B));
        }

    }

    public abstract class Image : IDisposable
    {
        protected SKImage skImage;
        //protected SKBitmap skBitmap;
        protected SKSurface OffscreenSurface;

        // Old snapshot waiting for GPU to finish
        private SKImage pendingDisposal;

        // Track if we need new snapshot
        private bool snapshotInvalidated = false;

        // A draw borrows the native image until SKCanvas has recorded the command.
        // Resource eviction must not close that image in the middle of the borrow.
        internal object NativeImageLock { get; } = new object();
        internal bool IsDisposed { get; private set; }

        public abstract int Width{get; protected set;}
        public abstract int Height{get; protected set;}

        // Ratio of physical pixels to logical units. > 1 means high-res (e.g. SVG rasterized at 4x).
        // DrawImage implementations must scale source rectangles by this value.
        public virtual float ScaleFactor => 1.0f;

        public Size Size{ get{ return new Size(Width, Height); }}

        public SKSurface GetSurface()
        {
            return OffscreenSurface;
        }

        // Returns true if this is a static/immutable image (from resources)
        // Borrowers must not dispose the native image; this Image remains its owner.
        public bool IsStaticImage()
        {
            return skImage != null && OffscreenSurface == null;
        }

        // Get SKImage - returns a borrowed reference (DO NOT DISPOSE by caller).
        // Concurrent borrowers must hold NativeImageLock through the native call.
        // The Image object owns this SKImage and will dispose it
        public SKImage GetSkImage()
        {
            lock (NativeImageLock)
            {
                if (IsDisposed)
                    throw new ObjectDisposedException(nameof(Image));
                if (IsStaticImage())
                    return skImage;

                if (OffscreenSurface != null)
                {
                    // For surfaces, create new snapshot if invalidated or none exists
                    if (skImage == null || snapshotInvalidated)
                    {
                        // CRITICAL: Flush first to ensure GPU commands complete
                        OffscreenSurface.Canvas.Flush();

                        // Dispose any previously pending snapshot - should be safe now
                        pendingDisposal?.Dispose();
                        pendingDisposal = null;

                        // Store current snapshot for deferred disposal
                        pendingDisposal = skImage;

                        // Create new snapshot
                        skImage = OffscreenSurface.Snapshot();
                        snapshotInvalidated = false;

                        // Don't dispose old snapshot yet - GPU might still be using it
                        // It will be disposed on NEXT snapshot creation or final Dispose()
                    }
                    return skImage;
                }
                throw new Exception("Bitmap has no SKImage");
            }
        }

        // Call this when the surface has been modified to invalidate cached snapshot
        public void InvalidateSnapshot()
        {
            lock (NativeImageLock)
            {
                if (IsDisposed)
                    return;
                // Just mark as invalidated - actual disposal happens in GetSkImage()
                // This prevents disposing while GPU might still be using it
                snapshotInvalidated = true;
            }
        }

        public virtual void Dispose()
        {
            lock (NativeImageLock)
            {
                if (IsDisposed)
                    return;
                IsDisposed = true;
                // This owner releases both immutable resources and surface snapshots.
                skImage?.Dispose();
                skImage = null;
                // Also dispose any pending snapshot
                if (pendingDisposal != null)
                {
                    pendingDisposal.Dispose();
                    pendingDisposal = null;
                }
                if (OffscreenSurface != null)
                {
                    OffscreenSurface.Dispose();
                    OffscreenSurface = null;
                }
            }
        }
	}

    public class Bitmap : Image
    {
        private float _scaleFactor = 1.0f;
        public override float ScaleFactor => _scaleFactor;

        // Takes ownership of the immutable resource.
        public Bitmap(SKImage image)
        {
            skImage = image;
            Width = image.Width;
            Height = image.Height;
        }

        // Takes ownership of the high-DPI image (e.g. SVG rasterized at higher scale).
        // logicalWidth/Height are the display dimensions; the SKImage has more physical pixels.
        public Bitmap(SKImage image, int logicalWidth, int logicalHeight)
        {
            skImage = image;
            Width = logicalWidth;
            Height = logicalHeight;
            _scaleFactor = logicalWidth > 0 ? (float)image.Width / logicalWidth : 1.0f;
        }

        public Bitmap(GRRecordingContext grContext, int w, int h)
        {
            this.Width = w;
            this.Height = h;
            var surfaceInfo = new SKImageInfo(
                w, 
                h,
                SKColorType.Rgba8888,
                SKAlphaType.Premul
            );
            OffscreenSurface = SKSurface.Create(grContext, false, surfaceInfo);
        }

        public Bitmap(int w, int h)
        {
            this.Width = w;
            this.Height = h;

            var info = new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
            OffscreenSurface = SKSurface.Create(info);
        }

        public Bitmap(MemoryStream ms)
        {
            throw new Exception("create bitmap from MemoryStream");
        }
        public Bitmap(Stream rs)
        {
            throw new Exception("create bitmap from Stream");
        }

        public Bitmap(string file)
        {
            throw new Exception("create bitmap from file");
        }

        public void Clear(Color color)
        {
            throw new Exception("Bitmap Clear");
        }

        public override int Width
        {
            get; protected set;
        }
        public override int Height
        {
            get; protected set;
        }
    }

    public class Pen : IDisposable
    {
        public Color Color;
        public int Width;

        public Pen(Color c)
        {
            this.Color = c;
            this.Width = 1;
        }

        public Pen(Color c, int width)
        {
            this.Color = c;
            this.Width = width;
        }
        public void Dispose()
        {
        }
    }


    public class Brush : IDisposable
    {
        public Color Color;
        public bool Solid = false;
        public bool Stroke = false;
        public int StrokeWidth = 1;

        public Brush(Color c)
        {
            this.Color = c;
        }

        public virtual Brush Clone()
        {
            return new Brush(this.Color);
        }

        public void Dispose()
        {
        }
    }

    public class SolidBrush : Brush
    {
        public SolidBrush(Color c) : base(c)
        {
            Solid = true;
        }

        public override Brush Clone()
        {
            return new SolidBrush(this.Color);
        }
    }

    public enum FontStyle
    {
        Regular,
        Bold,
        Italic,
    }
    
    public enum NamedSize
    {
        Default,
        Small,
        Medium,
        Large,
    }

    public class Font : IDisposable
    {

        public string Name;
        public int Size;
        public FontStyle Style;

        public Font(string face, int size, FontStyle style)
        {
            Size = size;
            Name = face;
            Style = style;
        }

        public void Dispose()
        {
        }

        public static Font? SystemFontOfSize(object size)
        {
            if (size is NamedSize namedSize)
            {
                switch (namedSize)
                {
                    case NamedSize.Small:
                        return new Font("Arial", 10, FontStyle.Regular);
                    case NamedSize.Medium:
                        return new Font("Arial", 12, FontStyle.Regular);
                    case NamedSize.Large:
                        return new Font("Arial", 14, FontStyle.Regular);
                    default:
                        return new Font("Arial", 12, FontStyle.Regular);
                }
            }
            else if (size is int intSize)
            {
                return new Font("Arial", intSize, FontStyle.Regular);
            }
            else
                return null;
        }

        public SKTypeface GetSKTypeface(string sampleText = null)
        {
            return SkiaFontManager.GetTypeface(
                Name, 
                (Style == FontStyle.Bold) ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
                SKFontStyleWidth.Normal,
                (Style == FontStyle.Italic) ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright,
                sampleText);
        }
        
        public SKFont ToSKFont(string sampleText = null)
        {
            return new SKFont(GetSKTypeface(sampleText), Size);
        }

    }

}