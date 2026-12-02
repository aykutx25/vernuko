using System.Reflection;
using System.Runtime.InteropServices;
using Foundation;
using UIKit;

namespace Vernuko.Mobile.iOS;

public static class Application
{
    public static void Main(string[] args)
    {
        MapSkiaToItsFramework();
        UIApplication.Main(args, null, typeof(AppDelegate));
    }

    /// <summary>
    /// With the iOS 26.0 bindings NuGet gives the app SkiaSharp's platform-neutral build, which looks for
    /// "libSkiaSharp" by that bare name; on iOS the library is a framework in the app bundle (it is there and
    /// linked). Without this the app stopped at start with DllNotFoundException. Not needed once the app targets
    /// SkiaSharp's own iOS build (iOS 26.2 bindings or newer, which need a newer Xcode on CI).
    /// </summary>
    private static void MapSkiaToItsFramework() =>
        NativeLibrary.SetDllImportResolver(typeof(SkiaSharp.SKImageInfo).Assembly, ResolveFramework);

    private static IntPtr ResolveFramework(string name, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (name is "libSkiaSharp" or "libHarfBuzzSharp")
        {
            var file = Path.Combine(NSBundle.MainBundle.BundlePath, "Frameworks", name + ".framework", name);
            if (NativeLibrary.TryLoad(file, out var handle))
            {
                return handle;
            }
        }

        return IntPtr.Zero;
    }
}
