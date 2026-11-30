namespace NivalisModdingToolkit;

// Implemented by a module that shows a panel which should pause other modules' input while it is open.
public interface IModuleOverlay
{
    // Whether the module's panel is currently open.
    bool OverlayOpen { get; }
}
