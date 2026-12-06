namespace LandscapeSprinklerDesigner.Utils;

/// <summary>
/// Enables click-through on <see cref="ToolStrip"/> and <see cref="MenuStrip"/> controls so the first click
/// activates the window and immediately invokes the clicked item instead of being swallowed.
/// </summary>
internal sealed class ToolStripClickThrough : NativeWindow
{
    private const int WM_MOUSEACTIVATE = 0x0021;
    private const int MA_ACTIVATE = 1;
    private const int MA_ACTIVATEANDEAT = 2;

    private ToolStripClickThrough(ToolStrip toolStrip)
    {
        if (toolStrip.IsHandleCreated)
        {
            AssignHandle(toolStrip.Handle);
        }

        toolStrip.HandleCreated += (_, _) => AssignHandle(toolStrip.Handle);
        toolStrip.HandleDestroyed += (_, _) => ReleaseHandle();
    }

    public static void Enable(params ToolStrip[] toolStrips)
    {
        foreach (var toolStrip in toolStrips)
        {
            _ = new ToolStripClickThrough(toolStrip);
        }
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);

        if (m.Msg == WM_MOUSEACTIVATE && m.Result == (IntPtr)MA_ACTIVATEANDEAT)
        {
            m.Result = (IntPtr)MA_ACTIVATE;
        }
    }
}
