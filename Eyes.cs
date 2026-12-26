using System;
using System.Windows;
using System.Windows.Media;

// Coordinates are in the full-resolution artwork, before cropping and scaling.
internal static class Eyes
{
    private sealed class Eye
    {
        public readonly Point L, R, Pupil;
        public readonly double Top, Bottom, Radius;
        public readonly Brush Skin;
        public readonly Pen Feather;
        public readonly Geometry Mask, Aperture;

        // Corners, heights of the upper and lower lids at mid-span, iris, local skin tone.
        public Eye(double x1, double y1, double x2, double y2, double top, double bottom,
                   double x, double y, double radius, int skin)
        {
            L = new Point(x1, y1);
            R = new Point(x2, y2);
            Pupil = new Point(x, y);
            Top = top;
            Bottom = bottom;
            Radius = radius;
            Color c = Color.FromRgb((byte)(skin >> 16), (byte)((skin >> 8) & 255), (byte)(skin & 255));
            Skin = new SolidColorBrush(c);
            Skin.Freeze();
            c.A = 120;
            Feather = new Pen(new SolidColorBrush(c), radius * .44) { LineJoin = PenLineJoin.Round };
            Feather.Freeze();
            Mask = Lens(L, R, top - radius * .44, bottom + radius * .25, radius * .32);
            Aperture = Lens(L, R, top + radius * .22, bottom, 0);
        }
    }

    private static readonly Eye[][] Poses = {
        // School uniform (desk.png for the resting pose)
        new[] { new Eye(193.3, 121.7, 209.7, 118.3, 114, 125.7, 204.7, 119.3, 4.7, 0xD3BFC0),
                new Eye(225.3, 99, 247.3, 91.7, 89, 101.3, 238.3, 94.7, 6, 0xE5D3D0) },
        new[] { new Eye(348, 252.7, 382.7, 233.3, 232, 250.7, 371.3, 240, 9.3, 0xDCC0BB),
                new Eye(430.7, 195.3, 488, 176.7, 178, 196, 462, 187.3, 12.7, 0xEDD0CA) },
        new[] { new Eye(1084.7, 398.7, 1108.3, 406.7, 399.7, 411.7, 1092, 405, 4.7, 0xE3CAC7) },
        new[] { new Eye(1481.3, 175.3, 1501.7, 175, 175, 181, 1495.3, 178.3, 5, 0xD4C1BF),
                new Eye(1530, 168, 1553.7, 160, 164.3, 169.3, 1542, 166.3, 4.7, 0xDEC7C3) },
        // Pilot suit (pilot.png)
        new[] { new Eye(186.7, 106.7, 203.3, 103, 101, 110.3, 198, 105.3, 4.7, 0xDBC8C7),
                new Eye(229, 94, 248.7, 89, 87.7, 96.3, 238, 92, 5.3, 0xE3D2CE) },
        new[] { new Eye(566.3, 258, 581, 250.7, 248.7, 258.3, 576.7, 253.3, 4.3, 0xDCC1BD),
                new Eye(602.7, 233.7, 624.3, 228, 226, 235.7, 614.7, 230.3, 5.3, 0xE7CDC8) },
        new[] { new Eye(1066.3, 435.7, 1086, 442.7, 437, 448.3, 1073.7, 442.3, 4, 0xDEC5BE) },
        new[] { new Eye(1476.3, 219.7, 1495, 217.3, 216.3, 223, 1488.3, 220, 4.7, 0xD6BEBB),
                new Eye(1520, 210, 1540.3, 203.7, 205.3, 212.7, 1530, 209, 4.7, 0xE5D1CB) },
        // Cardigan
        new[] { new Eye(189.3, 114, 204.7, 107.3, 106.3, 114.7, 199, 110.7, 4.3, 0xD3BCB8),
                new Eye(231.7, 99, 252.3, 96, 93.7, 102.3, 239.7, 98.3, 5, 0xDEC6BE) },
        new[] { new Eye(578.7, 258.7, 591.3, 250.3, 249.7, 256.7, 587, 252.3, 3.7, 0xD9BDB6),
                new Eye(613.7, 232.7, 636, 226.7, 226.3, 235, 625, 230.7, 5.3, 0xE2C5BF) },
        new[] { new Eye(1098.7, 425.3, 1120, 432.3, 426, 437, 1106.3, 430.7, 4, 0xE2C4BD) },
        new[] { new Eye(1496.3, 200.7, 1512.7, 200.7, 200, 205.3, 1508, 202.7, 4.7, 0xD3BEBB),
                new Eye(1540, 192.7, 1560.3, 185, 189.3, 195.3, 1549.7, 192.3, 4.7, 0xDDC5BE) },
        // Scarf
        new[] { new Eye(180.7, 117.3, 196.3, 111.7, 109.3, 118.3, 191.3, 113.7, 4.7, 0xD5C1C0),
                new Eye(213.7, 95.3, 234, 90, 88, 98, 224.3, 93.3, 5.3, 0xE0C6C0) },
        new[] { new Eye(560, 269, 574.7, 259.7, 260, 267, 569.7, 262.3, 4, 0xDDC2BF),
                new Eye(595, 244.7, 618.3, 236.7, 237, 246, 608, 240.7, 5.3, 0xEAD0CB) },
        new[] { new Eye(1066, 436.3, 1086, 441.3, 437, 446.7, 1072.7, 441.7, 4, 0xDFC4BD) },
        new[] { new Eye(1476.7, 212, 1495, 211.7, 211.3, 217.3, 1488.7, 214, 4.7, 0xD1BEBD),
                new Eye(1520.7, 206.3, 1541.3, 199, 202, 207.3, 1529.3, 204.7, 4.7, 0xE3CDC7) },
        // Hooded coat (winter.png for the standing pose)
        new[] { new Eye(381.3, 198.7, 418, 197.3, 191.3, 206, 402.7, 198.7, 8.7, 0xF3C3B1),
                new Eye(466.7, 198.7, 500.7, 197.3, 191.3, 206, 482, 198.7, 8.7, 0xF5C9B6) },
        new[] { new Eye(593.7, 320.3, 608.3, 312.7, 311.3, 319.7, 603.3, 314.7, 4.3, 0xE4C6C1),
                new Eye(627.3, 299, 649.7, 294.7, 292.3, 301.3, 639, 296.3, 5.7, 0xEDCCC3) },
        new[] { new Eye(1073.7, 465.7, 1093, 469.7, 465.3, 475.7, 1080.3, 469, 4.3, 0xECC9C0) },
        new[] { new Eye(1486.3, 250.7, 1502.3, 249, 248, 254.7, 1496, 251.7, 4, 0xE5C2BB),
                new Eye(1527.7, 247.3, 1547.3, 242, 241.3, 248.3, 1536.3, 244.7, 4.7, 0xECC8BD) },
        // Duffle coat, hood resting behind her shoulders. Desk poses use painted eyelids.
        new[] { new Eye(387,206,425,211,203,219,408,211,8.2,0xE6C6BB),
                new Eye(471,210,509,206,203,218,487,211,8.2,0xEACBC0) },
        new Eye[0],
        new[] { new Eye(1057,475,1076,479,475,483,1066,479,4.3,0xECCABE) },
        new[] { new Eye(1488,268,1507,272,269,275,1499,272,3.5,0xE1BFB4),
                new Eye(1527,270,1549,266,267,273,1538,270,3.6,0xE9CBBF) },
        // RADIO EVA × FILA. The desk blink is handled by DeskLids.
        new[] { new Eye(188,113,204,106,105.5,114.5,198,110,4.5,0xD3BCB8),
                new Eye(232,98,252,95,93,102,240,98,5,0xDEC6BE) },
        new Eye[0],
        new[] { new Eye(1099,425,1121,432,425,436,1106,431,4.4,0xE2C4BD) },
        new[] { new Eye(1495,201,1514,200,199.5,205.5,1508,202,4.5,0xD3BEBB),
                new Eye(1540,193,1561,185,189,196,1549,192,4.7,0xDDC5BE) },
    };

    // base22 has its own face angles and a painted downcast desk pose.
    private static readonly Eye[][] McEva = {
        new[] { new Eye(174.5,117.6,196,110.8,109.7,119.6,187.1,114.3,5.3,0xD6B9B3),
                new Eye(217,101.2,238.5,95.5,94.2,103.6,226.4,98.4,5.5,0xE3C6BE) },
        new Eye[0],
        new[] { new Eye(1097.5,428.2,1121,432.7,426.5,438.5,1104.5,431.4,4.6,0xE4C2BA) },
        new[] { new Eye(1496,205.2,1517.7,201.3,202.5,208,1510,204.3,4.5,0xD6B9B3),
                new Eye(1541,195.4,1562.3,184.2,188.6,195.5,1551.6,191.6,5.1,0xE6C7BD) }
    };

    private static readonly Brush Lash = Frozen(new SolidColorBrush(Color.FromRgb(62, 36, 44)));
    private static readonly Brush White = Frozen(new LinearGradientBrush(
        Color.FromRgb(196, 160, 159), Color.FromRgb(255, 244, 241), 90));
    private static readonly Brush Ruby = Frozen(new LinearGradientBrush(
        Color.FromRgb(48, 18, 32), Color.FromRgb(190, 74, 68), 90));
    private static readonly Brush Blush = Frozen(new RadialGradientBrush(
        Color.FromArgb(118, 238, 88, 98), Color.FromArgb(0, 242, 130, 122)));

    private static Brush Frozen(Brush b) { b.Freeze(); return b; }

    private static Geometry Lens(Point left, Point right, double upper, double lower, double margin)
    {
        double midX = (left.X + right.X) / 2, midY = (left.Y + right.Y) / 2;
        left.X -= margin;
        right.X += margin;
        var path = new StreamGeometry();
        using (var g = path.Open())
        {
            g.BeginFigure(left, true, true);
            g.QuadraticBezierTo(new Point(midX, 2 * upper - midY), right, true, true);
            g.QuadraticBezierTo(new Point(midX, 2 * lower - midY), left, true, true);
        }
        path.Freeze();
        return path;
    }

    public static void Draw(DrawingContext dc, int costume, int pose, Frame frame, Rect dest,
                            double blink, double lookX, double lookY, bool blush)
    {
        Rect crop = frame.Source;
        if (costume < 0 || (costume >= Poses.Length/4 && costume != Wardrobe.McEva) || pose < 0 || pose > 3 || pose==1 ||
            crop.Width <= 0 || crop.Height <= 0 || dest.Width <= 0 || dest.Height <= 0) return;
        double amount = Math.Min(1, Math.Max(0, blink));
        double attention = pose == 3 ? .3 : pose == 2 ? .55 : 1;
        double x = attention * Math.Max(-1, Math.Min(1, lookX));
        double y = attention * Math.Max(-1, Math.Min(1, lookY));
        if (amount == 0 && !blush && Math.Abs(x) + Math.Abs(y) < .01) return;
        double sx = dest.Width / crop.Width, sy = dest.Height / crop.Height;
        dc.PushTransform(new MatrixTransform(sx, 0, 0, sy, dest.X - crop.X * sx, dest.Y - crop.Y * sy));
        if(costume==5&&pose==0)
            dc.PushTransform(new ScaleTransform(SideModel.HeadX,SideModel.HeadY,SideModel.EyeX,SideModel.EyeY));
        foreach (Eye e in costume == Wardrobe.McEva ? McEva[pose] : Poses[costume * 4 + pose])
        {
            if (!crop.Contains(e.Pupil)) continue;
            double r = e.Radius;
            if (blush)
            {
                double dx = pose == 2 ? 0 : (pose == 1 ? .65 : .2);
                dc.DrawEllipse(Blush, null, new Point(e.Pupil.X + dx * r, e.Bottom + r * 1.5),
                               r * (pose == 2 ? 3.2 : 2.65), r * 1.6);
            }
            // Keep the unmodified illustration at rest. The upper lid travels much farther
            // than the lower one, with a slight rise at the lower rim before they meet.
            double fade = Math.Min(1, amount * 7);
            double focus = Math.Min(1, Math.Sqrt(x * x + y * y) * 1.75);
            if (fade > 0)
            {
                dc.PushOpacity(fade);
                dc.DrawGeometry(e.Skin, e.Feather, e.Mask);
                dc.Pop();
            }
            double meet = e.Bottom - (e.Bottom - e.Top) * .19;
            double top = e.Top + (meet - e.Top) * amount;
            double bottom = e.Bottom + (meet - e.Bottom) * amount;
            if (amount < .9 && (fade > 0 || focus > 0))
            {
                Geometry opening = amount == 0 ? e.Aperture :
                    Lens(e.L, e.R, Math.Min(bottom, top + r * .2), bottom, 0);
                var iris = new Point(e.Pupil.X + x * r * .54, e.Pupil.Y + y * r * .35);
                dc.PushOpacity(Math.Max(fade, focus));
                dc.PushClip(opening);
                if (costume == Wardrobe.McEva)
                {
                    // Retain the painted iris, upper shadow and glint during a
                    // glance. Only the pixels within the eyelids may move.
                    Rect painted = crop;
                    painted.Offset(iris - e.Pupil);
                    dc.DrawImage(frame.Image, painted);
                }
                else
                {
                    dc.DrawGeometry(White, null, opening);
                    dc.DrawEllipse(Ruby, null, iris, r, r * 1.2);
                    dc.DrawEllipse(Lash, null, new Point(iris.X, iris.Y - r * .17), r * .43, r * .62);
                    dc.DrawEllipse(Brushes.White, null, new Point(iris.X - r * .4, iris.Y - r * .21),
                                   r * .19, r * .19);
                }
                dc.Pop();
                dc.Pop();
            }
            if (fade > 0)
            {
                dc.PushOpacity(fade);
                double lash = costume == Wardrobe.McEva ? r * .72 : r;
                dc.DrawGeometry(Lash, null, Lens(e.L, e.R, top - lash * .36, top + lash * .34, lash * .16));
                dc.Pop();
            }
        }
        if(costume==5&&pose==0)dc.Pop();
        dc.Pop();
    }
}

