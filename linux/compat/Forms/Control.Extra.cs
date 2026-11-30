using System.Drawing;

namespace System.Windows.Forms
{
    public partial class Control
    {
        /// <summary>A control that scrolls its content on the wheel: the wheel does not bubble to its parent.</summary>
        internal virtual bool ConsumesWheel => false;
        /// <summary>Buttons other than the left one do not raise Click on buttons / check boxes.</summary>
        internal virtual bool HandlesClick(MouseButtons b) => true;
        internal bool HasWheelHandler => MouseWheel != null;
    }
}
