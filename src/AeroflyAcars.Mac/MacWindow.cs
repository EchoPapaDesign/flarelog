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
    public const int DefaultWidth = 1200, DefaultHeight = 750;
    public const int MinWidth = 1150, MinHeight = 700;
    public const int MaxWidth = 1440, MaxHeight = 900;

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

    private const nuint FullScreenPrimary = 1 << 7, FullScreenNone = 1 << 9;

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
        }
    }
}
