using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering;
using mage.UI;
using System;

namespace mage
{
    /// <summary>
    /// Picture box with a "Checked" toggle and an interpolation mode (declared in <c>Tools/FormTestRoom.cs</c> in the original, used by
    /// FormTestRoom and FormTestRoomFusion). Avalonia: an <see cref="Image"/> that stretches its picture (WinForms
    /// <c>PictureBoxSizeMode.StretchImage</c>) with <see cref="RenderOptions.BitmapInterpolationMode"/> = <see cref="InterpolationMode"/>
    /// (default NearestNeighbor = <c>BitmapInterpolationMode.None</c>) and a <see cref="Click"/> event (WinForms <c>PictureBox.Click</c>).
    /// </summary>
    public class PictureBoxInterpolation : Image
    {
        private mage.Drawing.Bitmap picture;
        private BitmapInterpolationMode interpolationMode = BitmapInterpolationMode.None;

        public PictureBoxInterpolation()
        {
            Stretch = Stretch.Fill;
            RenderOptions.SetBitmapInterpolationMode(this, interpolationMode);
        }

        /// <summary>Toggle state used by the item pictures of the test room windows</summary>
        public bool Checked { get; set; } = false;

        /// <summary>Interpolation used when the picture is stretched (original: <c>System.Drawing.Drawing2D.InterpolationMode</c>)</summary>
        public BitmapInterpolationMode InterpolationMode
        {
            get => interpolationMode;
            set
            {
                interpolationMode = value;
                RenderOptions.SetBitmapInterpolationMode(this, value);
            }
        }

        /// <summary>The picture (WinForms <c>PictureBox.Image</c>, here a <see cref="mage.Drawing.Bitmap"/> from Core)</summary>
        public mage.Drawing.Bitmap Picture
        {
            get => picture;
            set
            {
                picture = value;
                Source = value?.ToAvalonia();
            }
        }

        /// <summary>Raised when the left mouse button is released over the control (WinForms <c>Click</c>)</summary>
        public event EventHandler Click;

        /// <summary>Raises <see cref="Click"/> (also used by tests)</summary>
        public void PerformClick() => Click?.Invoke(this, EventArgs.Empty);

        protected override void OnPointerReleased(PointerReleasedEventArgs e)
        {
            base.OnPointerReleased(e);
            if (e.InitialPressMouseButton == MouseButton.Left && new Avalonia.Rect(Bounds.Size).Contains(e.GetPosition(this)))
            {
                PerformClick();
                e.Handled = true;
            }
        }
    }
}
