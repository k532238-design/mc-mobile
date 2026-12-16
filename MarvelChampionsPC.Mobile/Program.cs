using System;
using UIKit;

namespace MarvelChampionsPC.Mobile
{
    /// <summary>iOS 앱 진입점.</summary>
    public static class Application
    {
        private static void Main(string[] args)
        {
            UIApplication.Main(args, null, typeof(AppDelegate));
        }
    }
}
