using System;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameFoundation.Unity
{
    /// <summary>
    /// Hooks for automated playthroughs. A game's capture script presses buttons and calls <see cref="Shot"/>; on WebGL
    /// the browser driver (experiments/unity_core/tools/web-capture) takes the screenshot when it sees the log line
    /// "[Tag] shot name", on desktop the player saves it itself. "[Tag] drag back|front" asks the driver for a real drag.
    /// </summary>
    public static class CaptureProbe
    {
        /// <summary>True when the page address contains <paramref name="flag"/> (WebGL) or "-flag" is on the command line.</summary>
        public static bool Requested(string flag)
        {
            if (Application.platform == RuntimePlatform.WebGLPlayer) return (Application.absoluteURL ?? string.Empty).Contains(flag);
            return Array.IndexOf(Environment.GetCommandLineArgs(), "-" + flag) >= 0;
        }

        /// <summary>Value of "key=value" in the page address (WebGL) or "-key value" on the command line; empty if absent.</summary>
        public static string Param(string key)
        {
            var url = Application.absoluteURL ?? string.Empty;
            var at = url.IndexOf(key + "=", StringComparison.Ordinal);
            if (at >= 0)
            {
                var v = url.Substring(at + key.Length + 1);
                var end = v.IndexOf('&');
                return Uri.UnescapeDataString(end >= 0 ? v.Substring(0, end) : v);
            }
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, "-" + key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : string.Empty;
        }

        /// <summary>Screenshot folder for desktop runs: "-&lt;tag&gt;-dir" or persistentDataPath/capture.</summary>
        public static string Folder(string tag)
        {
            var dir = Param(tag + "-dir");
            if (dir.Length == 0) dir = Path.Combine(Application.persistentDataPath, "capture");
            if (Application.platform != RuntimePlatform.WebGLPlayer) Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>Takes (desktop) or requests (WebGL) a screenshot named <paramref name="name"/>.</summary>
        public static void Shot(string tag, string dir, string name)
        {
            if (Application.platform != RuntimePlatform.WebGLPlayer)
                ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"{name}-{Screen.width}x{Screen.height}.png"));
            Say(tag, "shot " + name);
        }

        /// <summary>Log line the driver reads, e.g. "finished", "drag back", "room ABCD".</summary>
        public static void Say(string tag, string message)
        {
            Debug.Log($"[{tag}] {message}");
        }
    }

    /// <summary>Pointer helpers shared by touch and mouse (legacy input; WebGL touches also arrive as the mouse).</summary>
    public static class PointerInput
    {
        /// <summary>True when the pointer (first touch, else mouse) is over a UI element.</summary>
        public static bool OverUi()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (Input.touchCount > 0) return es.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            return es.IsPointerOverGameObject();
        }
    }
}
