using System.Runtime.InteropServices;

namespace Orbit;

// Serialize calls into PDFium. The Win32 package is the non-JavaScript x64 build.
internal sealed class PdfPreview : IDisposable
{
    const string Library = "pdfium";
    static readonly object Gate = new();
    static int openDocuments;
    IntPtr document;
    internal int Count { get; }

    internal PdfPreview(string file)
    {
        lock (Gate)
        {
            if (openDocuments == 0) FPDF_InitLibrary();
            try
            {
                document = FPDF_LoadDocument(file, IntPtr.Zero);
                if (document == IntPtr.Zero) throw new InvalidDataException(L.PdfError);
                if (FPDF_GetSecurityHandlerRevision(document) >= 0) throw new InvalidDataException(L.PdfLocked);
                Count = FPDF_GetPageCount(document);
                if (Count < 1) throw new InvalidDataException(L.PdfError);
                openDocuments++;
            }
            catch
            {
                if (document != IntPtr.Zero) FPDF_CloseDocument(document);
                document = IntPtr.Zero;
                if (openDocuments == 0) FPDF_DestroyLibrary();
                throw;
            }
        }
    }

    public void Dispose()
    {
        lock (Gate)
        {
            if (document == IntPtr.Zero) return;
            FPDF_CloseDocument(document);
            document = IntPtr.Zero;
            if (--openDocuments == 0) FPDF_DestroyLibrary();
        }
    }

    internal BitmapSource Render(int index)
    {
        lock (Gate)
        {
            ObjectDisposedException.ThrowIf(document == IntPtr.Zero, this);
            var page = FPDF_LoadPage(document, index);
            if (page == IntPtr.Zero) throw new InvalidDataException(L.PdfError);
            try
            {
                double w = FPDF_GetPageWidthF(page), h = FPDF_GetPageHeightF(page);
                if (!double.IsFinite(w + h) || w <= 0 || h <= 0) throw new InvalidDataException(L.PdfError);
                double scale = 2400 / Math.Max(w, h);
                int width = Math.Max(1, (int)Math.Round(w * scale));
                int height = Math.Max(1, (int)Math.Round(h * scale));
                var pixels = FPDFBitmap_Create(width, height, 0);
                if (pixels == IntPtr.Zero) throw new InvalidDataException(L.PdfError);
                try
                {
                    if (FPDFBitmap_FillRect(pixels, 0, 0, width, height, 0xFFFFFFFF) == 0)
                        throw new InvalidDataException(L.PdfError);
                    FPDF_RenderPageBitmap(pixels, page, 0, 0, width, height, 0, 1);
                    DrawFormFields(page, pixels, width, height);
                    int stride = FPDFBitmap_GetStride(pixels);
                    var frame = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null,
                        FPDFBitmap_GetBuffer(pixels), checked(stride * height), stride);
                    frame.Freeze();
                    return frame;
                }
                finally { FPDFBitmap_Destroy(pixels); }
            }
            finally { FPDF_ClosePage(page); }
        }
    }

    void DrawFormFields(IntPtr page, IntPtr pixels, int width, int height)
    {
        if (FPDF_GetFormType(document) == 0) return;
        // FPDF_FORMFILLINFO v1: version followed by 16 null pointers.
        // Keep the structure alive for the lifetime of the read-only form environment.
        var info = Marshal.AllocHGlobal(17 * IntPtr.Size);
        try
        {
            for (int i = 0; i < 17; i++) Marshal.WriteIntPtr(info, i * IntPtr.Size, IntPtr.Zero);
            Marshal.WriteInt32(info, 1);
            var form = FPDFDOC_InitFormFillEnvironment(document, info);
            if (form == IntPtr.Zero) return;
            try
            {
                FORM_OnAfterLoadPage(page, form);
                FPDF_FFLDraw(form, pixels, page, 0, 0, width, height, 0, 1);
                FORM_OnBeforeClosePage(page, form);
            }
            finally { FPDFDOC_ExitFormFillEnvironment(form); }
        }
        finally { Marshal.FreeHGlobal(info); }
    }

    [DllImport(Library)] static extern void FPDF_InitLibrary();
    [DllImport(Library)] static extern void FPDF_DestroyLibrary();
    [DllImport(Library)] static extern IntPtr FPDF_LoadDocument([MarshalAs(UnmanagedType.LPUTF8Str)] string path, IntPtr password);
    [DllImport(Library)] static extern void FPDF_CloseDocument(IntPtr doc);
    [DllImport(Library)] static extern int FPDF_GetSecurityHandlerRevision(IntPtr doc);
    [DllImport(Library)] static extern int FPDF_GetPageCount(IntPtr doc);
    [DllImport(Library)] static extern IntPtr FPDF_LoadPage(IntPtr doc, int index);
    [DllImport(Library)] static extern void FPDF_ClosePage(IntPtr page);
    [DllImport(Library)] static extern float FPDF_GetPageWidthF(IntPtr page);
    [DllImport(Library)] static extern float FPDF_GetPageHeightF(IntPtr page);
    [DllImport(Library)] static extern IntPtr FPDFBitmap_Create(int width, int height, int alpha);
    [DllImport(Library)] static extern void FPDFBitmap_Destroy(IntPtr pixels);
    [DllImport(Library)] static extern int FPDFBitmap_FillRect(IntPtr pixels, int x, int y, int width, int height, uint color);
    [DllImport(Library)] static extern void FPDF_RenderPageBitmap(IntPtr pixels, IntPtr page, int x, int y, int width, int height, int rotation, int flags);
    [DllImport(Library)] static extern IntPtr FPDFBitmap_GetBuffer(IntPtr pixels);
    [DllImport(Library)] static extern int FPDFBitmap_GetStride(IntPtr pixels);
    [DllImport(Library)] static extern int FPDF_GetFormType(IntPtr doc);
    [DllImport(Library)] static extern IntPtr FPDFDOC_InitFormFillEnvironment(IntPtr doc, IntPtr info);
    [DllImport(Library)] static extern void FPDFDOC_ExitFormFillEnvironment(IntPtr form);
    [DllImport(Library)] static extern void FORM_OnAfterLoadPage(IntPtr page, IntPtr form);
    [DllImport(Library)] static extern void FORM_OnBeforeClosePage(IntPtr page, IntPtr form);
    [DllImport(Library)] static extern void FPDF_FFLDraw(IntPtr form, IntPtr pixels, IntPtr page, int x, int y, int w, int h, int rotation, int flags);
}
