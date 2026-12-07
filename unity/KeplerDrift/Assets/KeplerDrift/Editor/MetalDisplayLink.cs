// Turn off CAMetalDisplayLink in the generated Xcode project (2026-12-07, ported from Birdie Smash's stability fix).
// Why: Unity 6000.0.x drives frames on iOS with CAMetalDisplayLink. Unity's own issue (UUM-125778 / UUM-123207, "Game freezes
// after command buffer timeout error") says this path can freeze the game for seconds on kIOGPUCommandBufferCallbackErrorTimeout;
// Birdie saw a single 9985 ms frame mid-match on the same Unity version. The suggested workaround is to fall back to CADisplayLink:
// shouldUseMetalDisplayLink returns NO (6000.0.62f1 makes that the default). We stay on 6000.0.58f2 so the GameCI cache stays
// shared with Birdie, and patch the generated project instead of upgrading.
// Known cost: CADisplayLink dropped frames on iOS 26.0 (fixed by Apple in 26.1).
// If nothing matches, the build is not broken; the log says "METAL_DISPLAY_LINK NOT FOUND" (search the unity build log).
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace KeplerDrift.EditorTools
{
    public static class MetalDisplayLink
    {
        [PostProcessBuild(900)]
        public static void Patch(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS) return;
            string classes = Path.Combine(path, "Classes");
            if (!Directory.Exists(classes)) { Debug.LogWarning("METAL_DISPLAY_LINK NOT FOUND: no Classes folder (" + path + ")"); return; }
            int changed = 0;
            foreach (var f in Directory.GetFiles(classes, "*.*", SearchOption.AllDirectories))
            {
                if (!(f.EndsWith(".mm") || f.EndsWith(".m") || f.EndsWith(".h"))) continue;
                string s = File.ReadAllText(f);
                if (s.IndexOf("shouldUseMetalDisplayLink", System.StringComparison.Ordinal) < 0 && s.IndexOf("UNITY_USES_METAL_DISPLAY_LINK", System.StringComparison.Ordinal) < 0) continue;
                string y = PatchBody(s);
                // Compile-flag form used by some versions: #define UNITY_USES_METAL_DISPLAY_LINK 1 -> 0
                y = Regex.Replace(y, @"(#define\s+UNITY_USES_METAL_DISPLAY_LINK\s+)1\b", "${1}0");
                if (y != s) { File.WriteAllText(f, y); changed++; Debug.Log("METAL_DISPLAY_LINK disabled: " + f.Substring(path.Length)); }
            }
            if (changed == 0) Debug.LogWarning("METAL_DISPLAY_LINK NOT FOUND: no shouldUseMetalDisplayLink definition or flag; CAMetalDisplayLink may stay on");
        }

        // Rewrites the body of the shouldUseMetalDisplayLink definition (ObjC method or C function) to "{ return NO; }".
        // Declarations (";") and calls ("[self shouldUseMetalDisplayLink]") are skipped: between the name and the first '{' only
        // whitespace, a parameter list and line comments are allowed. Idempotent.
        public static string PatchBody(string s)
        {
            const string Name = "shouldUseMetalDisplayLink";
            int from = 0;
            while (true)
            {
                int i = s.IndexOf(Name, from, System.StringComparison.Ordinal);
                if (i < 0) return s;
                int j = i + Name.Length; from = j;
                if (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) continue;   // a longer identifier
                int k = j; while (k < s.Length && s[k] != '{' && s[k] != ';') k++;
                if (k >= s.Length || s[k] != '{') continue;
                if (!Regex.IsMatch(s.Substring(j, k - j), @"^\s*(\([^()\[\]]*\))?\s*(//[^\n]*\s*)*$")) continue;
                int d = 0, e = k;
                for (; e < s.Length; e++) { if (s[e] == '{') d++; else if (s[e] == '}') { d--; if (d == 0) break; } }
                if (e >= s.Length) return s;
                if (Regex.IsMatch(s.Substring(k, e - k + 1), @"^\{\s*return\s+(NO|false)\s*;\s*\}$")) return s;   // already off
                return s.Substring(0, k) + "{ return NO; }" + s.Substring(e + 1);
            }
        }
    }
}
