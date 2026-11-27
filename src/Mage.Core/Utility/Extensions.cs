using System;
using System.Collections.Generic;
using System.Drawing;
using mage.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace mage.Utility;

public static class Extensions
{
    // PORT-NOTE: SuspendDrawing/ResumeDrawing (WM_SETREDRAW on a WinForms Control) were dropped; they are UI only.

    public static Bitmap Crop(this Bitmap source, Rectangle area)
    {
        Bitmap cropped = new Bitmap(area.Width, area.Height);
        using (Graphics g = Graphics.FromImage(cropped))
        {
            g.DrawImage(source, new Rectangle(0, 0, cropped.Width, cropped.Height), 
                area, GraphicsUnit.Pixel);
        }
        return cropped;
    }
}
