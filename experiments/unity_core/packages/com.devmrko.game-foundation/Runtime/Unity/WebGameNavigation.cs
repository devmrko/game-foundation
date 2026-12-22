#if UNITY_5_3_OR_NEWER
using System;
using System.Runtime.InteropServices;
using UnityEngine;
namespace GameFoundation.Unity
{
    // Engine adapter only; consumers supply their deployed origin for desktop players.
    public static class WebGameNavigation
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void GFUiOpenSitePath(string path);
#endif
        public static void OpenSitePath(string path,string desktopOrigin)
        {
            if(string.IsNullOrEmpty(path)||!path.StartsWith("/",StringComparison.Ordinal)||path.StartsWith("//",StringComparison.Ordinal)||path.Contains("\\"))
                throw new ArgumentException("An absolute same-site path is required.",nameof(path));
#if UNITY_WEBGL && !UNITY_EDITOR
            GFUiOpenSitePath(path);
#else
            var origin=new Uri(desktopOrigin,UriKind.Absolute);
            if(origin.Scheme!="https"&&origin.Scheme!="http")throw new ArgumentException("HTTP(S) origin required.",nameof(desktopOrigin));
            Application.OpenURL(new Uri(origin,path).AbsoluteUri);
#endif
        }
    }
}
#endif
