using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// The last part of an outing can end on the floor. For this path, lift the
// figure out of the three matching stool drawings. Masks follow the hem and
// the far calf where they touch the painted seat. Coordinates are those of
// the full, unmodified 1774 x 887 four-pose sheets.
internal static class FloorBake {
    const int W=1774,H=887;
    static readonly string[][] Edge={
        new[]{
            "M360,556 L342,568 Q337,579 320,581 L316,582 294,586 277,590 284,620 Q298,672 282,719 Q269,786 277,820 L284,834",
            "M763,552 L742,570 735,590 723,636 712,634 Q675,626 650,611 L646,609 Q677,672 667,720 L668,760 674,810 678,825",
            "M1220,550 Q1206,566 1184,582 L1175,605 1160,645 Q1114,638 1089,622 L1085,620 Q1100,660 1097,705 L1093,764 1097,806 1101,820 1105,830"
        },
        new[]{
            "M320,521 L288,538 Q276,567 291,615 C311,678 276,745 281,802 L286,823",
            "M720,547 L683,566 Q659,581 659,600 C701,689 646,760 677,826",
            "M1210,554 L1180,571 C1140,586 1095,588 1084,600 C1086,622 1103,637 1098,690 Q1086,762 1099,825"
        },
        new[]{
            "M332,536 L319,554 329,680 315,684 314,690 284,697 Q276,735 273,765 L280,820",
            "M788,545 Q753,584 747,592 Q732,617 718,711 L680,705 Q680,732 676,755 L682,821",
            "M1240,557 L1219,571 Q1215,578 1203,583 L1181,595 1161,616 1139,719 1095,714 1091,760 1098,823"
        },
        new[]{
            "M342,555 L333,582 Q330,590 277,600 L283,633 Q299,672 275,752 L273,820",
            "M755,546 L740,577 727,614 717,637 Q684,632 659,627 L657,627 Q675,668 670,746 L679,818 679,830",
            "M1230,552 L1207,576 Q1184,590 1182,594 L1160,660 1095,656 Q1100,706 1096,760 L1100,817"
        },
        new[]{
            "M345,547 L337,568 Q335,576 299,581 L274,588 278,627 Q289,688 271,741 L271,816 274,823",
            "M776,538 L757,573 C746,597 739,613 731,636 Q697,632 653,620 L647,618 Q670,675 665,719 L665,785 672,813 675,826",
            "M1230,549 L1217,572 Q1214,581 1196,589 Q1180,596 1158,654 Q1120,649 1088,640 L1084,640 Q1099,670 1091,735 L1090,776 1095,814 1099,824"
        },
        new[]{
            "M345,547 L337,568 Q334,577 299,581 L274,588 278,627 Q289,688 271,741 L271,816 274,823",
            "M776,538 L757,573 C746,597 739,613 731,636 Q697,632 653,620 L647,618 Q670,675 665,719 L665,785 672,813 675,826",
            "M1230,549 L1217,572 Q1214,581 1196,589 Q1180,596 1158,654 Q1120,649 1088,640 L1084,640 Q1099,670 1092,735 L1092,776 1096,814 1100,824"
        }
    };

    static readonly string[] Thigh={
        "M940,476 L1130,418 1210,396 1280,465 1280,673 1093,643 1081,608 Q1064,589 1040,592 L975,616 920,599Z",
        "M947,469 L1151,412 1265,435 1269,583 1081,604 1000,592 947,589Z",
        "M930,468 L1181,394 1274,449 1274,736 1099,704 1042,678 1044,688 992,676 996,706 959,704Z",
        "M940,456 L1168,415 1270,490 1265,682 1087,647 Q1063,578 987,598 L940,582Z",
        "M940,464 L1164,423 1243,454 1254,681 1082,641 1069,610 Q1054,598 993,598 L940,592Z",
        "M940,464 L1164,423 1243,454 1254,681 1082,641 1069,610 Q1054,598 993,598 L940,592Z"
    };
    const string Torso="M901,8 L1302,8 1302,444 1200,451 1169,453 1040,445 900,456Z";
    const string Sleeve="M954,493 L1080,493 1126,477 1162,437 1199,438 1213,458 1180,480 1140,509 1103,570 992,570Z";
    static readonly string[] Calf={
        "M980,560 L1054,561 1085,604 1080,613 1093,635 1119,852 1115,891 959,891Z",
        "M956,555 L1068,566 1084,598 1084,624 1117,660 1117,891 956,891Z",
        "M987,570 L1095,628 1092,728 1123,856 1123,894 959,894Z",
        "M972,567 L1049,569 1079,604 1103,694 1110,890 960,890Z",
        "M982,564 L1053,565 1070,605 1095,680 1115,890 960,890Z",
        "M982,564 L1053,565 1070,605 1095,680 1115,890 960,890Z"
    };
    static void Piece(DrawingContext dc,BitmapSource img,Matrix m,string shape){
        dc.PushTransform(new MatrixTransform(m));
        dc.PushClip(Geometry.Parse(shape));
        dc.DrawImage(img,new Rect(0,0,W,H));
        dc.Pop();dc.Pop();
    }
    static BitmapSource Snapshot(DrawingVisual scene,int w,int h){
        var result=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        result.Render(scene);result.Freeze();return result;
    }
    static BitmapSource Clean(int id,BitmapSource img){
        var scene=new DrawingVisual();
        using(var dc=scene.RenderOpen()){
            int[] steps={0,441,883,1314};
            for(int i=0;i<3;i++){
                int r=steps[i+1],l=steps[i];
                string s=Edge[id][i]+" L"+(i==0?287:i==1?695:1112)+",870 "+r+",884 "+l+",884 "+l+",0 "+r+",0 "+r+",424Z";
                Piece(dc,img,Matrix.Identity,s);
            }
        }
        return Snapshot(scene,W,H);
    }
    static void Squat(DrawingContext dc,int id,BitmapSource img,double phase){
        double kx=id==2?1053:1042,ky=id==2?595:587;
        var thigh=Matrix.Identity;thigh.RotateAt(44*phase,kx,ky);
        var shins=Matrix.Identity;shins.RotateAt(phase>1?17:3.5,kx,ky);
        var waist=new Point(1170,451);
        var pivot=thigh.Transform(waist);
        var body=Matrix.Identity;
        body.RotateAt(-4.5*phase,waist.X,waist.Y);
        body.Translate(pivot.X-waist.X,pivot.Y-waist.Y);

        // Shape the contour where the torso tucks behind the raised thigh.
        // The second drawing bears weight lower and further back.
        bool low=phase>1;
        string edge=low ? new[]{
            "L1232,515 Q1228,536 1243,557 C1263,583 1280,611 1268,639 Q1264,671 1250,700",
            "L1210,520 Q1212,539 1231,562 C1256,595 1271,612 1264,644 Q1261,675 1242,704",
            "L1247,519 C1251,545 1285,580 1286,618 Q1290,650 1269,682",
            "L1252,511 L1236,538 C1235,559 1250,578 1253,624 Q1256,658 1248,685",
            "L1211,520 L1207,540 C1222,567 1258,601 1251,632 Q1258,656 1246,672",
            "L1211,520 L1207,540 C1222,567 1258,601 1251,632 Q1258,656 1246,672"
        }[id] : new[]{
            "L1227,461 Q1225,472 1242,493 Q1270,530 1266,575 Q1269,593 1254,615",
            "L1220,470 Q1252,501 1241,524 Q1272,563 1266,593",
            "L1239,456 Q1256,480 1254,513 Q1286,570 1276,599",
            "L1230,467 Q1242,492 1246,519 L1259,556 Q1262,580 1261,597",
            "L1216,469 Q1243,497 1246,529 Q1264,565 1256,591",
            "L1216,469 Q1243,497 1246,529 Q1264,565 1256,591"
        }[id];
        dc.PushClip(Geometry.Parse("M897,0 L1325,0 1325,437 "+edge+" L1316,738 1330,887 897,887Z"));
        // Carry the rounded kneecap across the seam of the two limb pieces.
        if(id==0||id==3){
            var knee=Matrix.Identity;knee.RotateAt(27*phase,kx,ky);
            Piece(dc,img,knee,"M935,545 1037,541 1043,596 988,610 950,640Z");
        }
        if(id>=4){
            var knee=Matrix.Identity;knee.RotateAt(26*phase,kx,ky);
            dc.PushClip(Geometry.Parse(low?"M989,573 Q993,549 1022,546 L1042,577 1008,604 989,584Z":"M991,567 Q1006,543 1032,545 L1027,581 994,592Z"));
            Piece(dc,img,knee,"M950,548 1060,545 1067,601 950,640Z");
            dc.Pop();
        }
        Piece(dc,img,shins,Calf[id]);
        if(id==2){
            // A loose pleat hangs below the bent knee. Use the dark reverse
            // of the skirt for the interior, then layer its finished hem.
            var inner=Matrix.Identity;inner.Translate(-91,low?0:6);
            dc.PushClip(Geometry.Parse(low?
                "M927,593 L982,560 1031,585 1043,657 977,676 Q929,655 927,593Z":
                "M936,639 L1001,600 1032,623 1020,693 963,682Z"));
            Piece(dc,img,inner,"M996,555 L1140,558 1134,664 1000,676Z");
            dc.Pop();
            var cloth=Matrix.Identity;cloth.RotateAt(30*phase,kx,ky);
            var fold=Matrix.Identity;fold.RotateAt(21*phase,kx,ky);
            Piece(dc,img,fold,"M963,555 1080,552 1080,665 1039,678 1000,688 968,686Z");
            Piece(dc,img,cloth,"M950,575 1090,569 1110,705 1040,676 1045,690 992,675 1000,718 950,720Z");
        }
        Piece(dc,img,thigh,Thigh[id]);
        Piece(dc,img,body,id==0&&low?"M898,0 L1290,0 1290,431 1140,437 1050,433 890,427Z":Torso);
        Piece(dc,img,thigh,id==0?"M970,509 1083,492 1115,477 1144,444 Q1157,427 1168,427 Q1178,436 1180,458 L1139,502 1080,566 986,564Z":Sleeve);
        if(id==2){
            var inner=Matrix.Identity;inner.Translate(low?-104:-89,low?-15:30);
            dc.PushClip(Geometry.Parse(low?"M939,623 Q964,637 990,638 L994,658 Q966,666 952,650Z":"M952,663 Q977,675 1000,677 L1006,691 Q980,689 962,684Z"));
            Piece(dc,img,inner,"M1010,591 L1114,591 1114,683 1010,665Z");
            dc.Pop();
        }
        if(id==0&&low){
            // The original cuff ends at a desk. Round the nearer elbow at
            // the new bend, using the adjacent blue fabric for the lining.
            var lining=Matrix.Identity;lining.Translate(88,66);
            dc.PushClip(Geometry.Parse("M1224,586 Q1243,606 1223,612 L1273,617 1261,585 1250,577 1235,579Z"));
            Piece(dc,img,lining,"M1100,490 L1200,486 1200,558 1100,558Z");
            dc.Pop();
        }
        dc.Pop();
    }
    public static void Make(int id,string file,string destination){
        var input=Pixels.Load(file);
        if(input.W!=W||input.H!=H)throw new InvalidDataException("Unexpected sheet "+file);
        var raw=BitmapSource.Create(W,H,96,96,PixelFormats.Bgra32,null,input.B,4*W);
        var clean=Clean(id,raw);
        var scene=new DrawingVisual();
        using(var dc=scene.RenderOpen()){
            dc.DrawImage(clean,new Rect(0,0,W,H));
            dc.PushTransform(new TranslateTransform(426,0));
            Squat(dc,id,clean,29.0/44);
            dc.Pop();
            dc.PushTransform(new TranslateTransform(876,0));
            Squat(dc,id,clean,54.0/44);
            dc.Pop();
        }
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Snapshot(scene,W+450,H)));
        using(var s=File.Create(destination))encoder.Save(s);
    }
#if STUDY
    [STAThread] static void Main(){
        for(int i=0;i<6;i++)Make(i,"art/continuity/"+(i==0?"sit0":"feel"+i+"3")+".png","qa/continuity/work/floor"+i+".png");
    }
#endif
}
