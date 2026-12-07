// Package stubs for the Unity-free compile gate (compile.sh). Type names only, members on purpose missing where possible:
// errors from lines that touch package API land in baseline.txt. Why stubs at all: when Roslyn sees a missing type at the
// declaration level it does not bind method bodies, and real body errors (name clashes, typos) would slip through.
// Input System is a package, not a module DLL: the few members GameRoot reads are stubbed so its body compiles.
namespace UnityEngine.InputSystem
{
    public class ButtonControl { public bool wasPressedThisFrame; public bool wasReleasedThisFrame; }
    public class Vector2Control { public UnityEngine.Vector2 ReadValue() { return default; } }
    public class Pointer { public static Pointer current; public ButtonControl press; public Vector2Control position; }
}
