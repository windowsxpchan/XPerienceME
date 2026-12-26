using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace XPerienceME
{
    /// <summary>
    /// Vector icon set, drawn in code so it is crisp at every size. Any icon can be replaced by dropping
    /// name.png into the Icons folder beside XPerienceME.exe or in the user's XPerienceME data folder.
    /// Drawing language (';' separated): F fill, G top,bottom gradient, S colour,width stroke, '-' clears, '*' is the tint colour.
    /// Shapes: R x y w h radius | O cx cy r | E x y w h | P polygon | L polyline | C bezier | A arc | D pie.
    /// </summary>
    internal static class Ico
    {
        static readonly Dictionary<string, string> color = new Dictionary<string, string>();   // 48 x 48
        static readonly Dictionary<string, string> glyph = new Dictionary<string, string>();   // 24 x 24
        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
        static readonly object gate = new object();

        const string Page = "G#FFFFFF,#E9EEF7;S#A9B6CC,1.2;P 10 4 29 4 38 13 38 44 10 44;F#C9D4E8;P 29 4 38 13 29 13;S-;";
        const string FolderBack = "G#E9A92B,#D8921A;R 4 9 18 12 3;R 4 13 40 28 3;";
        const string FolderFront = "G#FFDC7A,#F6BC3C;R 4 17 40 25 3;F#FFE9A8;R 5 18 38 1.4 0;";
        const string Screen = "G#4A5B7C,#2C3954;R 4 7 40 28 3;G#7CC0FF,#2C6BE0;R 7 10 34 22 1;";

        static Ico()
        {
            color["folder"] = FolderBack + FolderFront;
            color["folder-open"] = FolderBack + "G#FFE08A,#F6BC3C;P 10 20 47 20 41 42 4 42;";
            color["documents"] = FolderBack + "F#FFFFFF;R 13 6 22 24 1;F#8FA6CC;R 17 10 14 1.6 0;R 17 13.6 14 1.6 0;" + FolderFront;
            color["pictures"] = FolderBack + FolderFront + "F#FFFFFF;R 14 22 24 17 1.5;G#8CCBFF,#D9F0FF;R 16 24 20 13 0;F#4DA04A;P 16 37 23 29 28 34 31 31 36 37;F#FFC93C;O 31 27.5 2;";
            color["music"] = FolderBack + FolderFront + "F#2C6BE0;P 21 23 34 20 34 23.5 23.5 26 23.5 36 21 36;R 31.5 21 2.5 13 0;O 20 36.5 3.4;O 30.8 34.3 3.4;";
            color["videos"] = FolderBack + FolderFront + "F#33415E;R 13 22 24 17 2;F#FFFFFF;P 22 26 30 30.5 22 35;";
            color["desktop"] = Screen + "F#8795B0;R 19 35 10 4 0;R 13 39 22 3 1.5;F#FFFFFF;R 10 13 5 5 1;R 10 21 5 5 1;";
            color["computer"] = Screen + "F#8795B0;R 19 35 10 4 0;R 13 39 22 3 1.5;F#BBDFFF;P 7 10 28 10 13 32 7 32;";
            color["monitor"] = color["computer"];
            color["drive"] = "G#E3E9F3,#AAB7CD;P 9 14 39 14 45 27 3 27;G#C3CDDF,#8E9DB8;R 3 26 42 12 2.5;F#50C24C;O 38 32 2;F#6D7C98;R 8 31 18 2 1;";
            color["drive-system"] = color["drive"] + "F#E4572E;P 8 6 14 5 14 11 8 11.4;F#5BA83C;P 15.2 4.8 22 3.8 22 11 15.2 11;F#2C8BE0;P 8 12.4 14 12.2 14 18 8 17.4;F#F6BC3C;P 15.2 12.1 22 12 22 19 15.2 18.2;";
            color["drive-usb"] = "G#5A6C90,#36445F;R 14 16 20 28 4;G#EEF2F8,#B8C3D6;R 18 5 12 12 1;F#53627F;R 20.5 9 2.6 3 0;R 25 9 2.6 3 0;F#7FD0FF;O 24 37 2.4;";
            color["drive-cd"] = "G#F4F7FC,#AEBBD2;O 24 24 20;F#BFE3FF;D 6 6 36 36 200 40;F#FFD9EC;D 6 6 36 36 20 40;F#D9E1EE;O 24 24 8;S#8E9DB8,1.2;F#FFFFFF;O 24 24 3.6;";
            color["drive-net"] = color["drive"] + "F#2C6BE0;R 22.5 36 3 8 0;R 10 42 28 3 1.5;O 24 43.5 3.4;";
            color["floppy"] = "G#3F6FC9,#28498C;R 6 6 36 36 3;F#E9EEF7;R 13 24 22 18 1;F#C6D0E2;R 15 6 18 12 1;F#33518F;R 26 8 4 8 0;F#9DACC7;R 17 29 14 1.6 0;R 17 33 14 1.6 0;";
            color["network"] = "G#7CC0FF,#2C6BE0;O 24 21 16;S#D7ECFF,1.6;F-;E 16.5 5 15 32;L 8.5 21 39.5 21;C 11 12 18 16 30 16 37 12;C 11 30 18 26 30 26 37 30;S-;F#8795B0;R 22.5 37 3 5 0;R 8 41 32 3 1.5;F#50C24C;O 24 42.5 3.2;";
            color["recycle"] = "G#DDF0FF,#8DBBE3;P 9 14 39 14 35 44 13 44;S#6C9CC9,1.6;F#BBDDF8;E 7 9 34 9;S#FFFFFF,2.4;F-;A 17 23 14 14 -60 100;A 17 23 14 14 60 100;A 17 23 14 14 180 100;";
            color["recycle-full"] = "F#FFFFFF;S#A9B6CC,1;P 13 13 17 3 27 5 25 14;P 23 13 29 4 37 8 35 14;S-;" + color["recycle"];
            color["control"] = "G#6FA3F2,#2C5FC4;R 5 5 38 38 7;F#9DC1F8;R 12 15 24 2.4 1;R 12 23 24 2.4 1;R 12 31 24 2.4 1;F#FFFFFF;O 18 16.2 4;O 30 24.2 4;O 21 32.2 4;";
            color["printers"] = "F#FFFFFF;S#A9B6CC,1;R 13 5 22 14 1;S-;G#B9C4D8,#74839F;R 5 17 38 18 4;F#50C24C;O 37 22.5 1.8;F#FFFFFF;S#A9B6CC,1;R 12 29 24 14 1;S-;F#8FA6CC;R 16 33 16 1.6 0;R 16 37 12 1.6 0;";
            color["help"] = "G#6FA3F2,#2456B8;O 24 24 19;S#FFFFFF,4;F-;A 17 13 14 13 170 210;L 25.5 25.6 24 27.5 24 30;S-;F#FFFFFF;O 24 35.5 2.6;";
            color["run"] = "G#FFFFFF,#E4EAF4;S#A9B6CC,1.2;R 4 9 40 30 3;S-;G#4C86EA,#2C5FC4;R 4 9 40 8 3;R 4 13 40 4 0;F#FFFFFF;O 9 13 1.4;O 13.5 13 1.4;S#2C5FC4,3;F-;L 11 23 17 28 11 33;L 21 34 31 34;";
            color["search"] = "S#8795B0,6;F-;L 31 31 42 42;S#4C5F85,3;G#E2F2FF,#A3D1FB;O 20 20 14;S#FFFFFF,2.4;F-;A 11 11 18 18 190 70;";
            color["defaults"] = "G#FFFFFF,#E4EAF4;S#A9B6CC,1.2;R 6 6 36 36 4;S-;F#3F9B3A;R 11 12 8 8 2;F#2C6BE0;R 11 28 8 8 2;F#8FA6CC;R 23 14 14 3 1;R 23 30 14 3 1;S#FFFFFF,2;F-;L 13 16 14.6 17.8 17.4 14;";
            color["connect"] = Screen + "F#8795B0;R 13 39 22 3 1.5;R 21 35 6 4 0;F#FFFFFF;P 14 18 25 18 25 14 33 21 25 28 25 24 14 24;";
            color["recent"] = Page + "G#6FA3F2,#2456B8;O 33 34 11;S#FFFFFF,2.4;F-;L 33 27.5 33 34 38 36.5;";
            color["fonts"] = Page + "S#2C6BE0,3.6;F-;L 15 37 23.5 16 32 37;L 18.4 30 28.8 30;";
            color["tasks"] = Page + "G#FFB13C,#E98B14;O 33 34 11;S#FFFFFF,2.4;F-;L 33 27.5 33 34 28.5 37;";
            color["logon"] = "G#4C8DF0,#1D4FB4;R 3 6 42 31 5;F#FFFFFF;O 24 17 5;D 15 24 18 18 180 180;F#9AA7BD;R 17 39 14 3 1.5;";
            color["user"] = "G#6FA3F2,#2456B8;R 3 3 42 42 6;F#FFFFFF;O 24 18.5 8;D 9 29 30 32 180 180;";
            color["programs"] = "G#5FC25A,#36872F;R 5 5 17 17 3;G#6FA3F2,#2456B8;R 26 5 17 17 3;G#FFCB55,#EFA522;R 5 26 17 17 3;G#F08A5D,#D3512A;R 26 26 17 17 3;";
            color["display"] = Screen + "F#8795B0;R 19 35 10 4 0;R 13 39 22 3 1.5;G#5FC25A,#36872F;P 7 32 7 26 17 20 28 27 41 22 41 32;F#FFFFFF;O 33 16 3;";
            color["sound"] = "G#B9C4D8,#74839F;P 6 18 14 18 25 8 25 40 14 30 6 30;S#2C6BE0,3;F-;A 21 16 14 16 -50 100;A 19 10 24 28 -50 100;";
            color["mouse"] = "G#FFFFFF,#C6D1E4;S#8E9DB8,1.4;R 13 6 22 36 11;L 13 21 35 21;L 24 6 24 21;S-;F#2C6BE0;R 22 10 4 8 2;";
            color["keyboard"] = "G#FFFFFF,#CBD5E7;S#8E9DB8,1.4;R 3 13 42 23 4;S-;F#53627F;R 8 18 4 4 1;R 14 18 4 4 1;R 20 18 4 4 1;R 26 18 4 4 1;R 32 18 8 4 1;R 8 24 6 4 1;R 16 24 4 4 1;R 22 24 4 4 1;R 28 24 4 4 1;R 34 24 6 4 1;R 14 30 20 3 1;";
            color["clock"] = "G#6FA3F2,#2456B8;O 24 24 20;F#FFFFFF;O 24 24 16;S#33415E,3;F-;L 24 13 24 24 31 28;";
            color["power"] = "G#5FC25A,#36872F;R 4 15 36 19 4;F#36872F;R 41 20 4 9 1;F#FFFFFF;P 25 17 14 26 22 26 19 33 31 23 23 23;";
            color["security"] = "G#6FA3F2,#2456B8;P 24 3 41 9 40 26 34 37 24 45 14 37 8 26 7 9;F#FFFFFF;P 24 9 35 13 34 25 30 33 24 38;";
            color["firewall"] = "G#E0785A,#B5462B;R 5 8 38 32 3;S#F6D3C8,1.6;L 5 18.5 43 18.5;L 5 29.5 43 29.5;L 18 8 18 18;L 32 8 32 18;L 25 19 25 29;L 12 19 12 29;L 37 19 37 29;L 18 30 18 40;L 32 30 32 40;";
            color["admin"] = "S#8795B0,5;F-;L 12 38 28 22;S-;G#C6D1E4,#8E9DB8;D 22 5 22 22 -20 280;G#FFCB55,#EFA522;R 24 29 18 12 2;R 24 26 10 5 1.5;";
            color["accessibility"] = "G#6FA3F2,#2456B8;O 24 24 20;F#FFFFFF;O 24 13 3.4;S#FFFFFF,3.4;F-;L 13 20 24 21.5 35 20;L 24 21 24 28 18 37;L 24 28 30 37;";
            color["game"] = "G#5A6C90,#36445F;R 4 14 40 22 11;F#FFFFFF;R 11 23.4 10 3 1;R 14.5 20 3 10 1;F#50C24C;O 33 21 2.6;F#E4572E;O 37 27 2.6;";
            color["phone"] = "G#5A6C90,#36445F;R 5 12 38 11 5;R 10 22 28 20 4;F#BFE3FF;O 24 31.5 7;F#36445F;O 24 31.5 2.4;";
            color["scanner"] = "G#C6D1E4,#8E9DB8;P 6 8 40 14 40 18 6 24;G#B9C4D8,#74839F;R 4 26 40 12 3;F#7FD0FF;R 8 26 32 3 0;F#50C24C;O 38 34 1.8;";
            color["hardware"] = "G#5FC25A,#2E7A28;R 6 10 36 28 3;F#33415E;R 15 16 18 16 2;F#FFCB55;R 10 38 4 5 0;R 17 38 4 5 0;R 24 38 4 5 0;R 31 38 4 5 0;";
            color["internet"] = "G#7CC0FF,#2456B8;O 24 24 19;S#D7ECFF,1.8;F-;E 15 5 18 38;L 5 24 43 24;C 9 13 17 17 31 17 39 13;C 9 35 17 31 31 31 39 35;";
            color["region"] = color["internet"] + "S#8E9DB8,1;F#FFFFFF;R 26 28 18 16 2;S-;F#E4572E;R 26 28 18 5 1;";
            color["system"] = color["computer"] + "F#FFFFFF;O 24 21 7.5;S#2C6BE0,2.6;F-;L 24 20 24 25;S-;F#2C6BE0;O 24 17 1.6;";
            color["taskbar"] = "G#7CC0FF,#2C6BE0;R 4 8 40 32 3;F#1D4FB4;R 4 32 40 8 2;F#5FC25A;R 6 34 9 4 1.5;F#FFFFFF;R 18 34.6 7 2.8 1;R 27 34.6 7 2.8 1;";
            color["start"] = "G#7CC0FF,#2C6BE0;R 4 5 40 38 3;F#FFFFFF;R 8 10 22 28 2;F#5FC25A;R 11 13 6 5 1;F#FFCB55;R 11 21 6 5 1;F#E4572E;R 11 29 6 5 1;F#A9B6CC;R 19 14 8 2 0;R 19 22 8 2 0;R 19 30 8 2 0;";
            color["palette"] = "G#FFFFFF,#DCE4F1;S#A9B6CC,1.2;O 24 24 19;S-;F#E4572E;O 17 14 4;F#FFCB55;O 29 12.5 4;F#5FC25A;O 36 22 4;F#2C6BE0;O 12 25 4;F#8C5BD1;O 17 35 4;F#A9B6CC;O 32 33 5;";
            color["warning"] = "G#FFD25E,#F0A81E;P 24 5 45 42 3 42;S#5A3D00,4;F-;L 24 18 24 29;S-;F#5A3D00;O 24 35.5 2.4;";
            color["error"] = "G#EE6A5C,#C1352A;O 24 24 19;S#FFFFFF,4.4;L 17 17 31 31;L 31 17 17 31;";
            color["info"] = "G#6FA3F2,#2456B8;O 24 24 19;F#FFFFFF;O 24 15 2.8;R 21.6 20.5 4.8 15 1.5;";
            const string Sun = "S#F5A524,2.6;F-;L 24 3 24 8;L 24 40 24 45;L 3 24 8 24;L 40 24 45 24;L 9.2 9.2 12.7 12.7;L 35.3 35.3 38.8 38.8;L 9.2 38.8 12.7 35.3;L 35.3 12.7 38.8 9.2;S-;G#FFD75E,#F5A524;O 24 24 11;", SmallSun = "S#F5A524,2.2;F-;L 17 2 17 5;L 2 17 5 17;L 6.4 6.4 8.5 8.5;L 27.6 6.4 25.5 8.5;S-;G#FFD75E,#F5A524;O 17 17 9;", Cloud = "G#FFFFFF,#C3CFE4;S#9FB0CC,1;R 6 24 37 15 7.5;O 20 22 9;O 31 24 7.5;S-;F#F4F7FC;R 9 25 31 7 3;O 20 22 7.6;O 31 24 6.2;", Rain = "G#D5DEEE,#93A5C6;R 6 19 37 13 6.5;O 20 17 8.5;O 31 19 7;";
            color["w-sun"] = Sun; color["w-moon"] = "G#E6ECFF,#93A6E0;O 23 24 16;F#6F83C4;O 17 20 3;O 27 30 3.6;O 28 17 2;"; color["w-partly"] = SmallSun + Cloud; color["w-partly-night"] = "G#E6ECFF,#93A6E0;O 17 16 9;F#6F83C4;O 14 13 1.8;" + Cloud; color["w-cloud"] = "G#D5DEEE,#93A5C6;R 18 14 27 12 6;O 30 13 7;" + Cloud;
            color["w-fog"] = Rain + "S#8FA0BF,2.6;F-;L 9 37 39 37;L 14 43 34 43;"; color["w-rain"] = Rain + "S#2C7BE0,2.8;F-;L 15 36 12.5 42;L 25 36 22.5 42;L 35 36 32.5 42;"; color["w-snow"] = Rain + "F#5BA6E8;O 14 38 2.3;O 24 42 2.3;O 34 38 2.3;"; color["w-storm"] = Rain + "G#FFD75E,#F5A524;P 26 27 17 38 23 38 20 46 31 34 25 34 29 27;";
            color["news"] = "G#8B97A8,#5E6A7C;R 36 14 9 27 3;G#FFFFFF,#DCE4EF;S#9FB0CC,1;R 4 7 36 34 3;S-;F#2C6BE0;R 9 12 26 5 1;G#7CC0FF,#2C6BE0;R 9 21 12 14 1.5;F#A7B4C6;R 24 21 11 2.5 1;R 24 26.5 11 2.5 1;R 24 32 11 2.5 1;";
            color["widgets"] = "G#7CC0FF,#2C6BE0;R 5 5 17 22 3;G#FFCB55,#EFA522;R 26 5 17 13 3;G#5FC25A,#36872F;R 5 31 17 12 3;G#B98CF0,#8C5BD1;R 26 22 17 21 3;";
            color["archive"] = FolderBack + FolderFront + "F#8A5A12;R 22 17 4 3 0;R 24 20 4 3 0;R 22 23 4 3 0;R 24 26 4 3 0;G#E3E9F3,#8E9DB8;R 21 30 8 9 2;";

            // Document types: a page with a coloured band and a mark
            Doc("file", null, "F#B9C5DA;R 15 20 18 2 0;R 15 26 18 2 0;R 15 32 12 2 0;");
            Doc("text", "#6B7FA6", "F#8FA6CC;R 15 17 18 2 0;R 15 22 18 2 0;R 15 27 12 2 0;");
            Doc("word", "#2C5FC4", "S#2C5FC4,2.6;F-;L 15 17 18.5 29 24 19 29.5 29 33 17;");
            Doc("sheet", "#2F8A45", "S#2F8A45,1.8;F-;R 15 17 18 12 1;L 15 23 33 23;L 21 17 21 29;L 27 17 27 29;");
            Doc("slides", "#D3582A", "G#F2A17D,#D3582A;D 16 15 15 15 0 270;F#FBD9CA;D 18 13 15 15 270 90;");
            Doc("pdf", "#C1352A", "S#C1352A,2.2;F-;C 15 30 24 24 25 18 23 16;C 23 16 21 22 28 28 33 26;C 15 30 21 26 28 25 33 26;");
            Doc("image", "#2F9E8A", "G#8CCBFF,#DDF1FF;R 14 17 20 13 1;F#4DA04A;P 14 30 21 22 26 27 29 24 34 30;F#FFC93C;O 29.5 20.6 1.9;");
            Doc("audio", "#8C5BD1", "F#8C5BD1;P 21 17 31 15 31 18 23 20 23 28 21 28;R 29 16 2 10 0;O 20.6 28.4 2.8;O 28.6 26.4 2.8;");
            Doc("video", "#33415E", "F#33415E;R 14 17 20 13 2;F#FFFFFF;P 21.5 20 28 23.5 21.5 27;");
            Doc("code", "#B5652B", "S#B5652B,2.4;F-;L 20 18 15 23.5 20 29;L 28 18 33 23.5 28 29;");
            Doc("web", "#2C8BC4", "S#2C8BC4,1.8;F-;O 24 23 7.5;L 16.5 23 31.5 23;E 20.5 15.5 7 15;");
            Doc("gear", "#74839F", "S#74839F,5;F-;O 24 23 5;S#74839F,2.6;L 24 14 24 16;L 24 30 24 32;L 15 23 17 23;L 31 23 33 23;L 17.6 16.6 19 18;L 29 28 30.4 29.4;L 30.4 16.6 29 18;L 19 28 17.6 29.4;");
            Doc("font", "#4C5F85", "S#4C5F85,3;F-;L 16 30 24 15 32 30;L 19.4 25.6 28.6 25.6;");

            glyph["back"] = "L 11 5 4 12 11 19;L 4 12 20 12";
            glyph["forward"] = "L 13 5 20 12 13 19;L 20 12 4 12";
            glyph["up"] = "L 5 11 12 4 19 11;L 12 4 12 20";
            glyph["refresh"] = "A 4.5 4.5 15 15 -40 300;L 20 3.5 19 9 13.6 8";
            glyph["close"] = "L 6 6 18 18;L 18 6 6 18";
            glyph["min"] = "L 5 13 19 13";
            glyph["max"] = "R 5.5 5.5 13 13 1";
            glyph["restore"] = "R 4.5 8.5 11 11 1;L 8.5 8 8.5 4.5 19.5 4.5 19.5 15.5 16 15.5";
            glyph["down"] = "L 5 9 12 16 19 9";
            glyph["right"] = "L 9 5 16 12 9 19";
            glyph["left"] = "L 15 5 8 12 15 19";
            glyph["uparrow"] = "L 5 15 12 8 19 15";
            glyph["search"] = "O 10 10 6;L 14.6 14.6 20 20";
            glyph["note"] = "L 4 4 20 4 20 14 14 20 4 20 4 4;L 20 14 14 14 14 20;L 8 9 16 9";
            glyph["gear"] = "O 12 12 3;O 12 12 6.6;L 12 2.8 12 5.4;L 12 18.6 12 21.2;L 2.8 12 5.4 12;L 18.6 12 21.2 12;L 5.5 5.5 7.3 7.3;L 16.7 16.7 18.5 18.5;L 5.5 18.5 7.3 16.7;L 16.7 7.3 18.5 5.5";
            glyph["power"] = "A 4.5 5 15 15 -50 280;L 12 3 12 11";
            glyph["restart"] = "A 4.5 4.5 15 15 -40 300;L 20 3.5 19 9 13.6 8;S-;F*;O 12 12 2.4";
            glyph["sleep"] = "C 14 4 5 4 3 17 13 20;C 13 20 17 21 20 18 20.5 15.5;C 20.5 15.5 13 17 10 10 14 4";
            glyph["lock"] = "R 5 11 14 9 2;A 8 4 8 13 180 180;L 12 15 12 16.5";
            glyph["unlock"] = "R 5 11 14 9 2;A 8 3 8 13 180 150;L 12 15 12 16.5";
            glyph["widgets"] = "R 4 4 7 9 1.5;R 13 4 7 5 1.5;R 4 15 7 5 1.5;R 13 11 7 9 1.5";
            glyph["logoff"] = "L 13 4 5 4 5 20 13 20;L 10 12 21 12;L 17 8 21 12 17 16";
            glyph["switch"] = "O 8 8 3;A 3 13 10 10 180 180;L 14 9 21 9;L 18.4 6 21 9 18.4 12;L 21 16 14 16;L 16.6 13 14 16 16.6 19";
            glyph["menu"] = "L 4 7 20 7;L 4 12 20 12;L 4 17 20 17";
            glyph["more"] = "S-;F*;O 5 12 1.7;O 12 12 1.7;O 19 12 1.7";
            glyph["cut"] = "O 6.5 18 2.6;O 17.5 18 2.6;L 8 16 17 4;L 16 16 7 4";
            glyph["copy"] = "R 8.5 8.5 11 11 1.5;L 5 15 4.5 15 4.5 4.5 15 4.5 15 5";
            glyph["paste"] = "R 5 5 14 15.5 1.5;S*,3.4;L 9.5 5 14.5 5;S*,1.7;L 9 11 15 11;L 9 15 15 15";
            glyph["delete"] = "L 4 7 20 7;L 6.5 7 7.5 20 16.5 20 17.5 7;L 9 6.5 9 4 15 4 15 6.5;L 10.4 10.5 10.7 16.5;L 13.6 10.5 13.3 16.5";
            glyph["rename"] = "L 5 19 6 15 16 5 19 8 9 18 5 19";
            glyph["newfolder"] = "L 13 19 4 19 4 5 9.5 5 11.5 7.5 20 7.5 20 12;L 18 14.5 18 21.5;L 14.5 18 21.5 18";
            glyph["grid"] = "R 4.5 4.5 6 6 1;R 13.5 4.5 6 6 1;R 4.5 13.5 6 6 1;R 13.5 13.5 6 6 1";
            glyph["details"] = "L 4 6 6 6;L 9 6 20 6;L 4 12 6 12;L 9 12 20 12;L 4 18 6 18;L 9 18 20 18";
            glyph["tree"] = "L 5 4 5 18 10 18;L 5 9 10 9;R 11 6.5 8 5 1;R 11 15.5 8 5 1";
            glyph["volume"] = "P 4 9.5 7.5 9.5 12 5.5 12 18.5 7.5 14.5 4 14.5;A 10.5 8 7 8 -50 100;A 9 5 12 14 -50 100";
            glyph["mute"] = "P 4 9.5 7.5 9.5 12 5.5 12 18.5 7.5 14.5 4 14.5;L 15.5 9.5 20.5 14.5;L 20.5 9.5 15.5 14.5";
            glyph["unpin"] = "L 8.5 4 15.5 4;L 9.5 4 9 11 6.5 14 17.5 14 15 11 14.5 4;L 12 14 12 20.5;L 4 4 20 20";
            glyph["pin"] = "L 8.5 4 15.5 4;L 9.5 4 9 11 6.5 14 17.5 14 15 11 14.5 4;L 12 14 12 20.5";
            glyph["check"] = "L 5 12.5 10 17.5 19 7";
            glyph["home"] = "L 3.5 12 12 4 20.5 12;L 6 10 6 20 18 20 18 10";
            glyph["desktop"] = "R 3.5 5 17 11.5 1.5;L 8 20 16 20;L 12 16.5 12 20";
            glyph["user"] = "O 12 8 4;A 4.5 14 15 15 180 180";
            glyph["add"] = "L 12 5 12 19;L 5 12 19 12";
            glyph["save"] = "R 4.5 5 15 14 2;L 12 8 12 15.5;L 8.5 12.5 12 16 15.5 12.5";
            glyph["shortcut"] = "S*,2.6;L 6 18 17 7;L 8 6 18 6 18 16";
            glyph["props"] = "O 12 12 8;L 12 11 12 16;S-;F*;O 12 7.8 1.2";
            glyph["open"] = "R 4.5 6 15 13 1.5;L 4.5 10 19.5 10";
            glyph["eject"] = "P 5 13 12 5 19 13;L 5 18 19 18";
            glyph["tiles"] = "S-;F*;R 3 3 8.2 8.2 2;R 12.8 3 8.2 8.2 2;R 3 12.8 8.2 8.2 2;R 12.8 12.8 8.2 8.2 2";
            glyph["orb"] = "S-;F*;P 3 6.2 10.8 5 10.8 11.4 3 11.6;P 12.2 4.8 21 3.4 21 11.2 12.2 11.4;P 3 12.8 10.8 12.8 10.8 19.2 3 18;P 12.2 12.8 21 12.9 21 20.8 12.2 19.4";
        }
        static void Doc(string n, string band, string mark)
        {
            color[n] = Page + (band == null ? "" : "F" + band + ";R 10 35 28 9 0;") + mark;
        }

        public static IEnumerable<string> Names() { foreach (string k in color.Keys) yield return k; }
        public static bool Has(string n) { return color.ContainsKey(n); }

        /// <summary>Full-colour icon. The bitmap is shared, so callers must not dispose it.</summary>
        public static Bitmap Get(string name, int size)
        {
            string key = name + "@" + size + (name == "logo" ? Brand.Key : ""); Bitmap b;
            lock (gate)
            {
                if (cache.TryGetValue(key, out b)) return b;
                b = Custom(name, size);
                if (b == null && name == "logo") b = Brand.Logo(size);
                if (b == null) { string d; b = Render(color.TryGetValue(name, out d) ? d : color["file"], size, 48, Color.Black, false); }
                cache[key] = b; return b;
            }
        }
        public static Bitmap Glyph(string name, int size, Color c)
        {
            string key = "g:" + name + "@" + size + c.ToArgb(); Bitmap b;
            lock (gate)
            {
                if (cache.TryGetValue(key, out b)) return b;
                string d; b = Render(glyph.TryGetValue(name, out d) ? d : glyph["more"], size, 24, c, true);
                cache[key] = b; return b;
            }
        }
        public static void DrawGlyph(Graphics g, string name, Rectangle r, int size, Color c)
        {
            g.DrawImageUnscaled(Glyph(name, size, c), r.X + (r.Width - size) / 2, r.Y + (r.Height - size) / 2);
        }
        static Bitmap Custom(string name, int size)
        {
            foreach (string dir in new string[] { Path.Combine(Settings.Dir, "Icons"), Path.Combine(Application.StartupPath, "Icons") })
            {
                string f = Path.Combine(dir, name + ".png");
                if (!File.Exists(f)) continue;
                try { using (Image i = Image.FromFile(f)) return Resize(i, size, size); }
                catch (OutOfMemoryException) { Log.Write("Unreadable icon " + f); } // GDI+ reports bad images this way
            }
            return null;
        }
        public static Bitmap Resize(Image i, int w, int h)
        {
            Bitmap b = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(i, new Rectangle(0, 0, w, h), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel);
            }
            return b;
        }

        static Bitmap Render(string d, int size, int grid, Color tint, bool isGlyph)
        {
            Bitmap b = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.ScaleTransform(size / (float)grid, size / (float)grid);
                Color f1 = Color.Empty, f2 = Color.Empty, sc = isGlyph ? tint : Color.Empty; float sw = isGlyph ? 1.7f : 1;
                foreach (string raw in d.Split(';'))
                {
                    string c = raw.Trim(); if (c.Length == 0) continue;
                    string rest = c.Substring(1).Trim();
                    switch (c[0])
                    {
                        case 'F': f1 = f2 = Col(rest, tint); continue;
                        case 'G': f1 = Col(rest.Split(',')[0], tint); f2 = Col(rest.Split(',')[1], tint); continue;
                        case 'S': string[] s = rest.Split(','); sc = Col(s[0], tint); if (s.Length > 1) sw = Num(s[1]); continue;
                    }
                    string[] a = rest.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); float[] v = new float[a.Length];
                    for (int i = 0; i < v.Length; i++) v[i] = Num(a[i]);
                    using (GraphicsPath p = new GraphicsPath())
                    {
                        bool open = false;
                        switch (c[0])
                        {
                            case 'R': p.AddPath(Theme.Round(new RectangleF(v[0], v[1], v[2], v[3]), v[4]), false); break;
                            case 'O': p.AddEllipse(v[0] - v[2], v[1] - v[2], v[2] * 2, v[2] * 2); break;
                            case 'E': p.AddEllipse(v[0], v[1], v[2], v[3]); break;
                            case 'P': p.AddPolygon(Pts(v)); break;
                            case 'L': p.AddLines(Pts(v)); open = true; break;
                            case 'C': p.AddBezier(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7]); open = true; break;
                            case 'A': p.AddArc(v[0], v[1], v[2], v[3], v[4], v[5]); open = true; break;
                            case 'D': p.AddPie(v[0], v[1], v[2], v[3], v[4], v[5]); break;
                        }
                        if (!open && !f1.IsEmpty)
                        {
                            RectangleF bb = p.GetBounds(); bb.Inflate(0.5f, 0.5f);
                            using (LinearGradientBrush br = new LinearGradientBrush(bb, f1, f2, 90f)) g.FillPath(br, p);
                        }
                        if (!sc.IsEmpty)
                            using (Pen pen = new Pen(sc, sw)) { pen.StartCap = pen.EndCap = LineCap.Round; pen.LineJoin = LineJoin.Round; g.DrawPath(pen, p); }
                    }
                }
            }
            return b;
        }
        static PointF[] Pts(float[] v) { PointF[] p = new PointF[v.Length / 2]; for (int i = 0; i < p.Length; i++) p[i] = new PointF(v[i * 2], v[i * 2 + 1]); return p; }
        static float Num(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }
        static Color Col(string s, Color tint) { s = s.Trim(); return s == "-" ? Color.Empty : s == "*" ? tint : ColorTranslator.FromHtml(s); }

        // ---- choosing an icon for a file ------------------------------------------------

        static readonly Dictionary<string, string> byExt = BuildExt();
        static Dictionary<string, string> BuildExt()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] defs = {
                "text:txt log ini inf cfg md nfo diz csv", "word:doc docx rtf wri odt dot", "sheet:xls xlsx ods xlt", "slides:ppt pptx pps odp", "pdf:pdf",
                "image:jpg jpeg png gif bmp tif tiff webp dib emf wmf", "audio:mp3 wav wma ogg flac mid midi m4a aac cda", "video:avi wmv mpg mpeg mp4 mkv mov asf flv m4v",
                "archive:zip rar 7z cab tar gz bz2 iso", "code:cs c cpp h js vbs bat cmd py java php xml json css reg ps1 sql", "web:htm html mht url_",
                "gear:dll sys ocx drv vxd dat bin db manifest", "font:ttf ttc otf fon" };
            foreach (string s in defs) { string[] kv = s.Split(':'); foreach (string e in kv[1].Split(' ')) m["." + e] = kv[0]; }
            return m;
        }
        public static string ForExtension(string ext) { string v; return byExt.TryGetValue(ext, out v) ? v : null; }

        public static string ForDrive(string root)
        {
            try
            {
                switch (new DriveInfo(root).DriveType)
                {
                    case DriveType.CDRom: return "drive-cd";
                    case DriveType.Network: return "drive-net";
                    case DriveType.Removable: return root.ToUpperInvariant()[0] <= 'B' ? "floppy" : "drive-usb";
                }
                string sys = Environment.GetFolderPath(Environment.SpecialFolder.System);
                return sys.Length > 0 && char.ToUpperInvariant(sys[0]) == char.ToUpperInvariant(root[0]) ? "drive-system" : "drive";
            }
            catch (ArgumentException) { return "drive-net"; }
        }
        /// <summary>Name of a drawn icon for this path, or null when the shell's own icon should be used.</summary>
        public static string ForPath(string path, bool isDir)
        {
            if (!Settings.ModernIcons) return null;
            if (isDir)
            {
                if (path.Length <= 3) return ForDrive(path);
                string p = path.TrimEnd('\\');
                if (Util.Same(p, Places.Documents)) return "documents";
                if (Util.Same(p, Places.Pictures) || Util.Same(p, Places.CommonPictures)) return "pictures";
                if (Util.Same(p, Places.Music) || Util.Same(p, Places.CommonMusic)) return "music";
                if (Util.Same(p, Places.Videos)) return "videos";
                if (Util.Same(p, Places.DesktopDir)) return "desktop";
                if (Util.Same(p, Places.Fonts)) return "fonts";
                return "folder";
            }
            string ext = Path.GetExtension(path);
            if (ext.Length == 0) return "file";
            return ForExtension(ext);
        }

        public static Image FromHandle(IntPtr h, bool destroy)
        {
            if (h == IntPtr.Zero) return null;
            try { using (Icon i = Icon.FromHandle(h)) return i.ToBitmap(); }
            catch (ArgumentException) { return null; }
            catch (ExternalException) { return null; }
            finally { if (destroy) Native.DestroyIcon(h); }
        }
        public static Image ShellIcon(string path, IntPtr pidl, int size)
        {
            Native.SHFILEINFO fi = new Native.SHFILEINFO(); int cb = Marshal.SizeOf(typeof(Native.SHFILEINFO));
            // Image lists give the icon without the big XP shortcut arrow; ItemView adds a small one.
            {
                uint fl = 0x4000; // SHGFI_SYSICONINDEX
                IntPtr ok = pidl != IntPtr.Zero ? Native.SHGetFileInfoPidl(pidl, 0, ref fi, cb, fl | 8) : Native.SHGetFileInfo(path, 0, ref fi, cb, fl);
                Guid iid = new Guid("46EB5926-582E-4017-9FDF-E8998DAA0950"); IntPtr list;
                if (ok != IntPtr.Zero && Native.SHGetImageList(size > 32 ? 2 : size > 16 ? 0 : 1, ref iid, out list) == 0)
                {
                    Image i = FromHandle(Native.ImageList_GetIcon(list, fi.iIcon, 1), true);
                    if (i != null) return i;
                }
            }
            uint f = 0x100u | (size <= 16 ? 1u : 0u);
            if (pidl != IntPtr.Zero) Native.SHGetFileInfoPidl(pidl, 0, ref fi, cb, f | 8); else Native.SHGetFileInfo(path, 0, ref fi, cb, f);
            return FromHandle(fi.hIcon, true);
        }
    }

    internal delegate void ImageReady(Image i);

    /// <summary>One background STA thread that extracts shell icons and thumbnails, newest request first.</summary>
    internal static class IconLoader
    {
        class Job { public string Path; public bool Dir, Thumb; public int Size; public Control Target; public ImageReady Done; }
        static readonly LinkedList<Job> jobs = new LinkedList<Job>();
        static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        static Thread worker;

        /// <summary>Returns an icon at once when one is drawn or cached; otherwise queues it and returns a placeholder.</summary>
        public static Image Request(string path, bool dir, int size, bool thumb, Control target, ImageReady done)
        {
            string name = Ico.ForPath(path, dir);
            bool wantThumb = thumb && !dir && size >= 48 && Ico.ForExtension(Path.GetExtension(path)) == "image";
            if (name != null && !wantThumb) return Ico.Get(name, size);
            string key = path + "|" + size; Image img;
            lock (jobs)
            {
                if (!wantThumb && cache.TryGetValue(key, out img)) return img;
                Job j = new Job(); j.Path = path; j.Dir = dir; j.Size = size; j.Thumb = wantThumb; j.Target = target; j.Done = done;
                jobs.AddFirst(j);
                if (worker == null) { worker = new Thread(Run); worker.IsBackground = true; worker.SetApartmentState(ApartmentState.STA); worker.Priority = ThreadPriority.BelowNormal; worker.Start(); }
                Monitor.Pulse(jobs);
            }
            return Ico.Get(name != null ? name : dir ? "folder" : "file", size);
        }
        static void Run()
        {
            while (true)
            {
                Job j;
                lock (jobs) { while (jobs.Count == 0) Monitor.Wait(jobs); j = jobs.First.Value; jobs.RemoveFirst(); }
                if (j.Target.IsDisposed) continue;
                Image img = null;
                try
                {
                    if (j.Thumb) img = Thumbnail(j.Path, j.Size);
                    if (img == null && !j.Thumb)
                    {
                        img = Ico.ShellIcon(j.Path, IntPtr.Zero, j.Size);
                        if (img != null) lock (jobs) { if (cache.Count > 1500) cache.Clear(); cache[j.Path + "|" + j.Size] = img; }
                    }
                    if (img != null && j.Target.IsHandleCreated) j.Target.BeginInvoke(j.Done, img);
                }
                catch (InvalidOperationException) { } // target closed between the check and BeginInvoke
                catch (Exception e) { Log.Error("IconLoader " + j.Path, e); } // a bad file must not stop later icons
            }
        }
        static Image Thumbnail(string path, int size)
        {
            try
            {
                if (new FileInfo(path).Length > 40 * 1024 * 1024) return null;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (Image i = Image.FromStream(fs, false, false))
                {
                    double k = Math.Min((size - 2) / (double)i.Width, (size - 2) / (double)i.Height); if (k > 1) k = 1;
                    int w = Math.Max(1, (int)(i.Width * k)), h = Math.Max(1, (int)(i.Height * k));
                    Bitmap b = new Bitmap(size, size);
                    using (Bitmap s = Ico.Resize(i, w, h)) using (Graphics g = Graphics.FromImage(b)) g.DrawImage(s, (size - w) / 2, (size - h) / 2, w, h);
                    return b;
                }
            }
            catch (ArgumentException) { return null; }
            catch (OutOfMemoryException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
