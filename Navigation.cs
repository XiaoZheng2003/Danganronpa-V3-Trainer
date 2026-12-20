using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Controls;
using static V3Studio.UiKit;

namespace V3Studio
{
    internal static class Navigation
    {
        // All paths in a 20 × 20 view box. No font or external theme dependency.
        private static readonly string[] paths={
            "M6.4,6 A3.6,3.6 0 1 1 13.6,6 A3.6,3.6 0 1 1 6.4,6 M3,17.5 C3,10.2 17,10.2 17,17.5",
            "M3,4.5 H17 Q18,4.5 18,5.5 V14.5 Q18,15.5 17,15.5 H3 Q2,15.5 2,14.5 V5.5 Q2,4.5 3,4.5 M5,8 H8 V11 H5 Z M11,8 H15 M11,11 H14",
            "M3,17 L3,2 M3,3 L15,3 L12,7 L15,11 L3,11 M1,17.5 H8",
            "M6.2,5 H13.8 C16.5,5 17.3,7.2 18.3,13.4 Q18.6,18 15.6,16 L13,13.4 H7 L4.4,16 Q1.4,18 1.7,13.4 C2.7,7.2 3.5,5 6.2,5 Z M4.6,9.2 H8.2 M6.4,7.5 V11 M12.3,10 L12.5,10 M14.5,8.4 L14.7,8.4",
            "M2,6 L10,2 L18,6 L10,10 Z M2,6 V14 L10,18 L18,14 V6 M10,10 V18 M6,4 L14,8",
            "M10,2 L17,4 V9 Q17,14 10,18 Q3,14 3,9 V4 Z M10,5.5 V14 M7.2,9 H12.8",
            "M3,4 H17 Q18,4 18,5 V14 Q18,15 17,15 H3 Q2,15 2,14 V5 Q2,4 3,4 M7,18 H13 M10,15 V18 M5,10 H7 L9,7 L11,12 L13,9 H15",
            "M2,16 A9,9 0 1 1 18,16 L2,16 M10,13 L15,7 M5,11 L6,11 M10,5 L10,6 M15,11 L16,11 M9.5,13 A0.55,0.55 0 1 0 10.5,13 A0.55,0.55 0 1 0 9.5,13",
            "M3,8 A7.3,7.3 0 1 1 3,12 M3,3 V8 H8 M10,6 V10 L13,12",
            "M2,17 H18 M4,14 V10 H6 V14 Z M9,14 V6 H11 V14 Z M14,14 V3 H16 V14 Z",
            "M10,5 Q7,2 2,4 V16 Q6,14 10,17 Q14,14 18,16 V4 Q13,2 10,5 V17",
            "M3,9 V17 H17 V9 M2,6 H18 V9 H2 Z M10,6 V17 M10,6 C2,6 5,-2 10,6 C15,-2 18,6 10,6",
            "M10,17 L3,10 C-1,4 6,0 10,6 C14,0 21,4 17,10 Z"
        };
        internal static FrameworkElement Glyph(int i,bool selected)
        {
            var p=new Path {Data=Geometry.Parse(paths[i]),Stroke=Paint(selected?"#FF659F":"#BAC0D1"),
                StrokeThickness=1.4,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,
                StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.None,Width=20,Height=20,VerticalAlignment=VerticalAlignment.Center};
            return p;
        }
    }
}