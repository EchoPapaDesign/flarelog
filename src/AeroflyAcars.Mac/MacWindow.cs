using System.Runtime.InteropServices;

namespace AeroflyAcars.Mac;

/// <summary>
/// Größe des Programmfensters auf dem Mac. Photino setzt Mindest- und Höchstmaß nur beim Erstellen; der grüne Knopf
/// schaltet aber in den Vollbildmodus, und dort gelten sie nicht – das Fenster wurde beliebig groß (Testbericht beta.8).
/// Deshalb: Grenzen direkt am NSWindow setzen und den Vollbildmodus abschalten. Der grüne Knopf vergrößert dann nur
/// bis zum Höchstmaß („Zoomen“).
/// </summary>
internal static class MacWindow
{
    // Feste Größe ohne Größenänderung (Testbericht AeRodri, beta.10): passt auf jedes MacBook (13" Air: 1280 × 832).
    public const int DefaultWidth = 1200, DefaultHeight = 750;
    public const int MinWidth = DefaultWidth, MinHeight = DefaultHeight;
    public const int MaxWidth = DefaultWidth, MaxHeight = DefaultHeight;

    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    [StructLayout(LayoutKind.Sequential)]
    private struct NSSize
    {
        public double Width, Height;
        public NSSize(double w, double h) { Width = w; Height = h; }
    }

    [DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
    [DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr r, IntPtr s);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendIndex(IntPtr r, IntPtr s, nuint i);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nuint SendUInt(IntPtr r, IntPtr s);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendSize(IntPtr r, IntPtr s, NSSize size);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendUIntArg(IntPtr r, IntPtr s, nuint v);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendPtr(IntPtr r, IntPtr s, IntPtr a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendPtrRet(IntPtr r, IntPtr s, IntPtr a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendBool(IntPtr r, IntPtr s, byte v);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr SendRgba(IntPtr r, IntPtr s, double red, double green, double blue, double alpha);

    private const nuint FullScreenPrimary = 1 << 7, FullScreenNone = 1 << 9;

    /// <summary>
    /// Titelleiste dunkel wie die Oberfläche: dunkles Erscheinungsbild, Leiste durchsichtig auf Flarelog-Dunkelgrau
    /// (#12151A) – statt des hellen Streifens oben (Testbericht AeRodri).
    /// </summary>
    private static void DarkTitleBar(IntPtr window)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8("NSAppearanceNameDarkAqua");
        try
        {
            var name = SendPtrRet(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), utf8);
            var appearance = SendPtrRet(objc_getClass("NSAppearance"), sel_registerName("appearanceNamed:"), name);
            if (appearance != IntPtr.Zero) SendPtr(window, sel_registerName("setAppearance:"), appearance);
        }
        finally { Marshal.FreeCoTaskMem(utf8); }
        SendBool(window, sel_registerName("setTitlebarAppearsTransparent:"), 1);
        var color = SendRgba(objc_getClass("NSColor"), sel_registerName("colorWithSRGBRed:green:blue:alpha:"),
            0x12 / 255.0, 0x15 / 255.0, 0x1A / 255.0, 1.0);
        if (color != IntPtr.Zero) SendPtr(window, sel_registerName("setBackgroundColor:"), color);
    }

    /// <summary>Auf dem Hauptthread aufrufen, nachdem das Fenster erstellt ist.</summary>
    public static void Constrain()
    {
        var app = Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));
        var windows = Send(app, sel_registerName("windows"));
        nuint count = SendUInt(windows, sel_registerName("count"));
        for (nuint i = 0; i < count; i++)
        {
            var w = SendIndex(windows, sel_registerName("objectAtIndex:"), i);
            SendSize(w, sel_registerName("setMinSize:"), new NSSize(MinWidth, MinHeight));
            SendSize(w, sel_registerName("setMaxSize:"), new NSSize(MaxWidth, MaxHeight));
            nuint behavior = SendUInt(w, sel_registerName("collectionBehavior"));
            SendUIntArg(w, sel_registerName("setCollectionBehavior:"), (behavior & ~FullScreenPrimary) | FullScreenNone);
            DarkTitleBar(w);
        }
    }
}
