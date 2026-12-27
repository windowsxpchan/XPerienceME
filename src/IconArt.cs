using System;
using System.Collections.Generic;

namespace XPerienceME
{
    /// <summary>The drawings themselves, on a 48 x 48 grid: rounded shapes, soft diagonal light and no outlines.</summary>
    internal static class IconArt
    {
        const string Blue = "B#6CC0FF,#1F6FE5;", Deep = "B#4C8DF5,#1B46B8;", Green = "B#7BDC8A,#1E9A57;", Orange = "B#FFC25C,#F0801E;", Red = "B#FF8A73,#D93A3A;", Purple = "B#BE93FF,#6D3FDB;", Teal = "B#66E0D6,#118F9C;", Pink = "B#FF9CC8,#D9368B;", Slate = "B#8FA0BE,#4B5B7C;", Dark = "B#4A5977,#1F2942;", Light = "B#FFFFFF,#DCE5F3;", Grey = "B#D3DCEA,#93A3BF;";
        const string Page = Light + "P 14 3 29 3 40 14 40 41 37 45 11 45 8 41 8 8 11 3;F#B4C3DC;P 29 3 40 14 32 14 29 11;";
        const string FolderBack = "B#F7B23E,#DB8414;R 4 7 19 14 4;R 4 11 40 29 4.5;";
        const string FolderFront = "B#FFE594,#FFB732;R 4 16 40 26 4.5;F#90FFF6D8;R 7 17.4 34 1.4 .7;";
        const string Stand = "B#C2CDDF,#8494B1;R 20 34 8 7 0;R 12 39.5 24 3.6 1.8;";
        const string Screen = Dark + "R 3 5 42 31 4.5;" + Blue + "R 6 8 36 25 2.5;F#26FFFFFF;P 6 9 26 8 14 33 6 33;";
        const string Disk = "B#EEF2F9,#B9C5DA;P 12 11 36 11 45 27 3 27;" + Grey + "R 3 25 42 14 4;F#38D67A;O 38 32 2.1;F#66768F;R 8 30.9 17 2.2 1.1;";
        static string Tile(string fill) { return fill + "R 4 4 40 40 10;F#22FFFFFF;R 5.5 5.5 37 18 8.5;"; }
        static string Round(string fill) { return fill + "O 24 24 20.5;"; }
        const string W = "F#FFFFFF;", Line = "F-;S#FFFFFF,";

        public static void Draw(Dictionary<string, string> c)
        {
            // Places
            c["folder"] = FolderBack + FolderFront;
            c["folder-open"] = FolderBack + "B#FFEAA6,#FFBA38;P 12 19 45 19 47 21 42 40 40 42 6 42 4 40 10 21;";
            c["documents"] = Deep + "R 12 3 28 37 5;" + Blue + "R 7 8 28 37 5;" + W + "R 13 17 16 2.6 1.3;R 13 24 16 2.6 1.3;R 13 31 10 2.6 1.3;";
            c["pictures"] = Tile("B#74D0FF,#1C78E8;") + "F#FFE27A;O 33 16 4.2;F#D8F1FF;P 5 37 18 20 31 37;" + W + "P 19 38 30 26 43 38 41 42 38 43 10 43 7 41 5 37;";
            c["music"] = Tile("B#FF9E7A,#D92F6E;") + W + "O 17.5 32.5 5;O 32 29.5 5;P 19.5 14 37 10.5 37 16.5 22.5 19.5 22.5 32.5 19.5 32.5;R 34 12 3 17.5 0;";
            c["videos"] = Tile(Purple) + "F#40FFFFFF;R 8 9 4 4 1;R 8 17 4 4 1;R 8 27 4 4 1;R 8 35 4 4 1;R 36 9 4 4 1;R 36 17 4 4 1;R 36 27 4 4 1;R 36 35 4 4 1;" + W + "P 19 15.5 21 15 33 23 33 25 21 33 19 32.5;";
            c["desktop"] = Screen + Stand + "F#E6FFFFFF;R 10 12 5 5 1.4;R 10 20 5 5 1.4;F#66FFFFFF;R 6 29 36 4 2;";
            c["computer"] = Screen + Stand; c["monitor"] = c["computer"];
            c["network"] = Blue + "O 24 20 17;" + Line + "2;E 16.5 3 15 34;L 7.5 20 40.5 20;S-;" + Stand.Replace("R 20 34 8 7 0;", "") + "F#38D67A;O 24 41 4.6;";
            c["connect"] = Screen + Stand + W + "P 13 18 25 18 25 13.5 35 20.5 25 27.5 25 23 13 23;";
            c["internet"] = Round("B#63D3FF,#1A5BD8;") + Line + "2.2;E 15 3.5 18 41;L 4 24 44 24;C 8 13 17 17 31 17 40 13;C 8 35 17 31 31 31 40 35;";
            c["recycle"] = "B#E6F4FF,#8FC2EE;P 8 13 40 13 36 43 33 45 15 45 12 43;F#6FA9DC;R 5 8 38 6 3;" + "F-;S#FFFFFF,2.8;A 17 21 14 14 -70 95;A 17 21 14 14 50 95;A 17 21 14 14 170 95;";
            c["recycle-full"] = "F#FFFFFF;P 11 10 15 2 28 4 27 11;F#DCE7F6;P 22 10 28 1 39 5 36 11;" + c["recycle"];
            c["printers"] = Light + "R 13 3 22 16 2.5;" + Slate + "R 4 15 40 20 5;F#38D67A;O 37.5 21 2;" + Light + "R 12 27 24 18 2.5;F#9DB0D0;R 16 32 16 2 1;R 16 37 11 2 1;";
            c["archive"] = FolderBack + FolderFront + "F#A9660F;R 21.4 16 2.6 3.4 0;R 24 19.4 2.6 3.4 0;R 21.4 22.8 2.6 3.4 0;" + Grey + "R 19.5 27 9 11 3;F#5C6B87;R 22.6 32 2.8 3.4 1.2;";

            // Drives
            c["drive"] = Disk;
            c["drive-system"] = Disk + "F#F25022;R 17 5 6.4 6.4 1;F#7FBA00;R 24.6 5 6.4 6.4 1;F#00A4EF;R 17 12.6 6.4 6.4 1;F#FFB900;R 24.6 12.6 6.4 6.4 1;";
            c["drive-usb"] = Grey + "R 17 3 14 14 2;F#4B5B7C;R 20 7 3 4 .8;R 25 7 3 4 .8;" + Deep + "R 13 14 22 31 6;F#8FE3FF;O 24 37 2.6;";
            c["drive-cd"] = "B#F6F8FD,#B3C1DA;O 24 24 20.5;F#A08FE3FF;D 4 4 40 40 200 45;F#A0FFB8DE;D 4 4 40 40 20 45;F#E3EAF5;O 24 24 8;F#7F90AE;O 24 24 3.8;";
            c["drive-net"] = Disk + "F#1F6FE5;R 22.7 38 2.6 5 0;R 9 41.6 30 3 1.5;" + Blue + "O 24 43 3.8;";
            c["floppy"] = Deep + "R 5 5 38 38 6;" + W + "R 12 24 24 19 3;F#CFE2FF;R 14 5 19 13 2;F#1B46B8;R 26 7 4 9 1.2;F#9DB0D0;R 16 30 16 2 1;R 16 35 11 2 1;";

            // Settings
            c["control"] = Tile(Blue) + "F#80FFFFFF;R 11 14 26 3 1.5;R 11 22.5 26 3 1.5;R 11 31 26 3 1.5;" + W + "O 18 15.5 4.6;O 31 24 4.6;O 21 32.5 4.6;";
            c["display"] = Screen + Stand + "F#FFE27A;O 33 14.5 3.2;F#7BDC8A;P 6 31 17 19 30 33 8 33;F#1E9A57;P 19 33 31 21 42 30 41 33;";
            c["sound"] = Slate + "P 5 17 13 17 24 7 26 8 26 40 24 41 13 31 5 31 3 29 3 19;" + "F-;S#2F86F0,3.8;A 20 15 16 18 -52 104;A 18 7.5 26 33 -52 104;";
            c["mouse"] = Light + "R 12 4 24 40 12;F#C3D0E5;R 23.2 5 1.6 15 0;R 12 19 24 1.6 0;" + Blue + "R 21.4 9 5.2 9 2.6;";
            c["keyboard"] = Slate + "R 2 11 44 27 6;F#F2F6FD;R 7 16 5 5 1.2;R 14 16 5 5 1.2;R 21 16 5 5 1.2;R 28 16 5 5 1.2;R 35 16 6 5 1.2;R 7 23 7 5 1.2;R 16 23 5 5 1.2;R 23 23 5 5 1.2;R 30 23 11 5 1.2;F#8FD0FF;R 14 30 20 4.4 1.4;";
            c["clock"] = Round(Blue) + W + "O 24 24 15.5;S#24324F,3.2;F-;L 24 14.5 24 24 30.5 28;S-;F#F0801E;O 24 24 2.4;";
            c["power"] = Slate + "R 41 19 5 10 2;" + Dark + "R 2 13 40 22 6;" + Green + "R 5.5 16.5 24 15 3;" + W + "P 25 14 13 26 20 26 17 34 30 22 22.6 22;";
            c["security"] = Blue + "P 24 2 43 9 42 26 35 38 24 46 13 38 6 26 5 9;" + "F#30FFFFFF;P 24 2 43 9 42 26 35 38 24 46;" + Line + "4;L 15.5 23.5 22 30 33 17.5;";
            c["firewall"] = "B#FF9D7A,#CF4326;R 4 7 40 34 6;" + Line + "2;L 4 18.3 44 18.3;L 4 29.6 44 29.6;L 17 8 17 18;L 32 8 32 18;L 24.5 19 24.5 29;L 11 19 11 29;L 38 19 38 29;L 17 30 17 40;L 32 30 32 40;";
            c["admin"] = Slate + "R 3 14 42 28 6;" + "F-;S#4B5B7C,3.6;L 16 14 16 8 32 8 32 14;S-;F#33FFFFFF;R 3 14 42 12 6;" + Orange + "R 19 23 10 9 2.6;";
            c["accessibility"] = Round(Blue) + W + "O 24 12.6 3.8;" + Line + "3.8;L 12.5 19.5 24 21.5 35.5 19.5;L 24 21.5 24 28.5 17.5 37.5;L 24 28.5 30.5 37.5;";
            c["game"] = Purple + "R 2 12 44 25 12.5;" + W + "R 9 22.8 12 3.6 1.8;R 13.2 18.6 3.6 12 1.8;F#FFE27A;O 32.5 28 3;F#FF9CC8;O 37.5 21 3;";
            c["phone"] = Dark + "R 4 10 40 13 6.5;" + Slate + "R 8 20 32 23 6;" + W + "O 24 31.5 7.6;F#4B5B7C;O 24 31.5 2.8;";
            c["scanner"] = Grey + "P 8 6 41 13 42 16 40 18 5 23 5 9;" + Slate + "R 3 24 42 16 5;F#7CE0FF;R 7 25.6 34 3.2 1.6;F#38D67A;O 38.5 34.4 2;";
            c["hardware"] = "F#E9A92B;R 13 3 3.4 42 1.2;R 22.3 3 3.4 42 1.2;R 31.6 3 3.4 42 1.2;R 3 13 42 3.4 1.2;R 3 22.3 42 3.4 1.2;R 3 31.6 42 3.4 1.2;" + Dark + "R 8 8 32 32 5;" + Green + "R 15 15 18 18 3.5;";
            c["region"] = c["internet"] + Light + "R 25 25 21 20 4;F#E8483C;R 25 25 21 7 3;F#9DB0D0;R 29 35 4 3 1;R 36 35 4 3 1;R 29 40 4 2.6 1;";
            c["system"] = Screen + Stand + W + "O 24 20.5 9;F#1F6FE5;O 24 16 1.8;R 22.4 19.4 3.2 6.6 1.6;";
            c["taskbar"] = Tile(Blue) + "F#D8FFFFFF;R 8 32 32 8 3;F#1F6FE5;R 11 34 4 4 1;F#F0801E;R 18 34 4 4 1;F#1E9A57;R 25 34 4 4 1;F#9DB0D0;R 32 34 5 4 1;";
            c["start"] = Tile(Blue) + "F#F2FFFFFF;R 11 8 26 32 4;F#1F6FE5;R 15 12 5 5 1.2;F#F0801E;R 21.6 12 5 5 1.2;F#1E9A57;R 28.2 12 5 5 1.2;F#D9368B;R 15 19 5 5 1.2;F#6D3FDB;R 21.6 19 5 5 1.2;F#118F9C;R 28.2 19 5 5 1.2;F#B4C3DC;R 15 29 18 2.4 1.2;R 15 34 12 2.4 1.2;";
            c["palette"] = "B#FFFFFF,#D7E1F1;O 24 24 20.5;F#F2503C;O 17 13 4.4;F#FFB732;O 29.5 11.5 4.4;F#2DBE6C;O 37 21.5 4.4;F#1F6FE5;O 11 24.5 4.4;F#6D3FDB;O 17 35.5 4.4;F#A9B9D4;O 32.5 33.5 5.4;";
            c["fonts"] = Tile(Deep) + Line + "4;L 13.5 36 24 12 34.5 36;L 17.5 28 30.5 28;";
            c["logon"] = Screen + Stand + W + "O 24 16 4.8;D 15.5 22.5 17 18 180 180;";
            c["defaults"] = Light + "R 5 4 38 40 7;F#2DBE6C;R 10.5 11 10 10 3;F#1F6FE5;R 10.5 27 10 10 3;F#A9B9D4;R 24 14.4 14 3.2 1.6;R 24 30.4 14 3.2 1.6;" + Line + "2.2;L 13 16.2 15 18.2 18.4 13.8;L 13 32.2 15 34.2 18.4 29.8;";
            c["programs"] = "B#7BDC8A,#1E9A57;R 4 4 18.5 18.5 5;" + "B#6CC0FF,#1F6FE5;R 25.5 4 18.5 18.5 5;" + "B#FFD36B,#F0961E;R 4 25.5 18.5 18.5 5;" + "B#FF9C82,#DF4A32;R 25.5 25.5 18.5 18.5 5;";
            c["widgets"] = "B#6CC0FF,#1F6FE5;R 4 4 18.5 23 5;" + "B#FFD36B,#F0961E;R 25.5 4 18.5 13 5;" + "B#7BDC8A,#1E9A57;R 4 30 18.5 14 5;" + "B#BE93FF,#6D3FDB;R 25.5 20 18.5 24 5;";
            c["news"] = Slate + "R 33 14 12 30 5;" + Light + "R 3 5 36 39 6;F#1F6FE5;R 8.5 11 25 5.4 1.8;" + Blue + "R 8.5 21 11.5 16 2.5;F#A9B9D4;R 23 21.4 10.5 2.6 1.3;R 23 27.6 10.5 2.6 1.3;R 23 33.8 7 2.6 1.3;";

            // People, help and messages
            c["user"] = Round(Blue) + W + "O 24 18 7.4;D 10.5 28 27 30 180 180;";
            c["users"] = "B#9FD6FF,#4C8DF5;O 34 17 6.6;D 22 26 24 28 180 180;" + Deep + "O 17.5 16 8.4;D 2 27 31 34 180 180;";
            c["help"] = Round(Blue) + Line + "4.2;A 16.8 12 14.4 13.6 170 210;L 25.6 25.2 24 27.2 24 29.4;S-;" + W + "O 24 35.6 2.8;";
            c["info"] = Round(Blue) + W + "O 24 14.4 3;R 21.4 20.4 5.2 16 2.6;";
            c["warning"] = "F#F5A91E;S#F5A91E,5;P 24 7 43 40 5 40;S-;" + "B#FFD968,#F5A01A;P 24 6 43 40 5 40;" + "S#5A3A00,4.4;F-;L 24 18 24 28;S-;F#5A3A00;O 24 34.8 2.6;";
            c["error"] = Round(Red) + Line + "4.6;L 17 17 31 31;L 31 17 17 31;";
            c["run"] = Dark + "R 3 6 42 36 7;F#30FFFFFF;R 3 6 42 10 7;" + Line + "3.6;L 11 23 18 29 11 35;L 23 35 34 35;S-;F#FF7A6B;O 9.6 11 1.6;F#FFD968;O 14.6 11 1.6;F#7BDC8A;O 19.6 11 1.6;";
            c["search"] = "F-;S#66768F,7;L 32 32 41.5 41.5;S#2F86F0,4.4;B#EAF6FF,#A9D8FF;O 20 20 14.4;F-;S#C0FFFFFF,2.6;A 11 11 18 18 190 75;";
            c["recent"] = Page + Blue + "O 34 34 11.5;" + Line + "2.8;L 34 27.4 34 34 39 36.6;";
            c["tasks"] = Page + Orange + "O 34 34 11.5;" + Line + "2.8;L 34 27.4 34 34 29.4 37.4;";

            // Weather
            const string Sun = "S#FFB02E,3.2;F-;L 24 3 24 7;L 24 41 24 45;L 3 24 7 24;L 41 24 45 24;L 9.2 9.2 12 12;L 36 36 38.8 38.8;L 9.2 38.8 12 36;L 36 12 38.8 9.2;S-;B#FFE070,#FF9F1C;O 24 24 12;", Small = "S#FFB02E,2.6;F-;L 17 2.4 17 4.6;L 2.4 17 4.6 17;L 6.4 6.4 8 8;L 27.6 6.4 26 8;S-;B#FFE070,#FF9F1C;O 17 17 9.4;";
            const string Cloud = "F#FFFFFF;B#FFFFFF,#C6D5EC;R 5 24 39 16 8;O 20 22 10;O 32 25 8;B#FFFFFF,#DCE7F6;R 10 26 28 9 4;", Rain = "B#DCE6F5,#8CA2C8;R 5 18 39 15 7.5;O 20 16.5 9.5;O 32 19 7.6;";
            c["w-sun"] = Sun; c["w-moon"] = "B#F0EEFF,#8E9EEA;O 23 24 17;F#7F8FDC;O 17 20 3.2;O 27 31 3.8;O 28 17 2.2;"; c["w-partly"] = Small + Cloud; c["w-partly-night"] = "B#F0EEFF,#8E9EEA;O 17 16 9.6;F#7F8FDC;O 14 13 2;" + Cloud; c["w-cloud"] = "B#C2CFE4,#8CA2C8;R 18 13 27 13 6.5;O 30 12.5 7.4;" + Cloud;
            c["w-fog"] = Rain + "S#93A7CB,3;F-;L 9 38 39 38;L 14 44 34 44;"; c["w-rain"] = Rain + "S#2F86F0,3.2;F-;L 15 37 12.8 42.6;L 25 37 22.8 42.6;L 35 37 32.8 42.6;"; c["w-snow"] = Rain + "F#5BB4F5;O 14 39 2.6;O 24 43 2.6;O 34 39 2.6;"; c["w-storm"] = Rain + "B#FFE070,#FF9F1C;P 26 27 16 38.6 22.6 38.6 19.4 47 32 34.4 25.4 34.4 29.4 27;";

            // Windows' own programs
            c["notepad"] = Blue + "R 7 5 34 40 6;" + W + "R 11 13 26 28 3;F#A9C6F2;R 15 19 18 2.4 1.2;R 15 25 18 2.4 1.2;R 15 31 11 2.4 1.2;F#1B46B8;R 13.6 2.6 3 8 1.5;R 22.5 2.6 3 8 1.5;R 31.4 2.6 3 8 1.5;";
            c["wordpad"] = Page + "F#1F6FE5;R 14 17 14 2.8 1.4;F#A9B9D4;R 14 24 20 2.4 1.2;R 14 30 14 2.4 1.2;" + Orange + "P 41 22 46 27 31 42 24.6 43.6 26 37;";
            c["calc"] = Slate + "R 7 3 34 42 6;F#D9F0FF;R 12 8 24 9 2.4;F#F2F6FD;R 12 21 6 5 1.4;R 21 21 6 5 1.4;R 12 28.5 6 5 1.4;R 21 28.5 6 5 1.4;R 12 36 6 5 1.4;R 21 36 6 5 1.4;F#FFB732;R 30 21 6 5 1.4;R 30 28.5 6 12.5 1.4;";
            c["paint"] = "B#FFFFFF,#D3DFF2;O 22 26 18.5;F#F2503C;O 14 19 3.8;F#FFB732;O 23 14 3.8;F#2DBE6C;O 11 29 3.8;F#1F6FE5;O 18.5 37 3.8;F#8094B8;O 29.5 34 4.6;" + Slate + "P 43 3 46 6 32 25 27.5 21;" + Purple + "P 27.5 21 32 25 29 30 21 31 24 24;";
            c["mail"] = Blue + "R 3 9 42 31 6;F#D8ECFF;P 3 13 45 13 45 16 25 29 23 29 3 16;" + "F-;S#FFFFFF,2.6;L 5 14 24 27.4 43 14;";
            c["media"] = Round(Orange) + W + "P 18.5 14 20.6 13.2 35 23 35 25 20.6 34.8 18.5 34;";
            c["terminal"] = c["run"];
            c["registry"] = Teal + "R 4 24 19 19 4;" + Blue + "R 25 24 19 19 4;" + Purple + "R 14.5 4 19 18 4;";
            c["taskmgr"] = Tile(Dark) + "F#30FFFFFF;R 9 32 30 1.4 .7;R 9 23 30 1.4 .7;R 9 14 30 1.4 .7;F-;S#5EE08D,3.4;L 9 30 16 30 20.5 15 27 35 31.5 24 39 24;";
            c["mixer"] = Tile(Slate) + "F#60FFFFFF;R 12.5 10 3 28 1.5;R 22.5 10 3 28 1.5;R 32.5 10 3 28 1.5;" + W + "R 9 25 10 6 2.4;R 19 14 10 6 2.4;R 29 29 10 6 2.4;";
            c["recorder"] = Round(Red) + W + "R 18.6 9 10.8 19 5.4;" + Line + "2.8;A 14 16 20 17 0 180;L 24 33 24 38;";
            c["cleanup"] = Disk + "S#F0961E,3;F-;L 42 3 30 17;S-;" + Orange + "P 27 12.5 35 19.5 29 28 17 25;";
            c["defrag"] = "B#2DBE6C,#1E9A57;R 4 4 11 11 2.6;R 18.5 33 11 11 2.6;B#6CC0FF,#1F6FE5;R 18.5 4 11 11 2.6;R 4 18.5 11 11 2.6;R 33 18.5 11 11 2.6;B#FF9C82,#DF4A32;R 33 4 11 11 2.6;R 18.5 18.5 11 11 2.6;F#B4C3DC;R 4 33 11 11 2.6;R 33 33 11 11 2.6;";
            c["charmap"] = Tile(Teal) + Line + "3.8;C 15 36 20 32 12 26 14 19;C 14 19 17 9 31 9 34 19;C 34 19 36 26 28 32 33 36;L 13 36 19 36;L 29 36 35 36;";
            c["narrator"] = Tile(Purple) + W + "R 9 11 30 20 6;P 15 28 25 28 15 39;F#6D3FDB;R 14 17 20 2.6 1.3;R 14 22.6 13 2.6 1.3;";
            c["remote"] = Slate + "R 3 5 30 22 4;" + Blue + "R 5.6 7.6 24.8 16.8 2;" + Dark + "R 15 19 30 22 4;" + Teal + "R 17.6 21.6 24.8 16.8 2;" + Stand.Replace("R 20 34 8 7 0;R 12 39.5 24 3.6 1.8;", "R 24 42.4 13 2.8 1.4;");
            c["movie"] = Dark + "R 4 17 40 27 5;F#40FFFFFF;R 9 24 30 14 2.5;" + W + "P 20 26 29 31 20 36;" + Slate + "P 4 11 42 3 44 10 6 18;" + W + "P 11 9.6 17 8.3 15 14.8 9 16;P 24 6.8 30 5.6 28 12 22 13.4;P 36 4.3 42 3 41 9.4 35 10.6;";
            c["chat"] = Green + "R 3 5 32 24 8;P 8 25 18 25 8 36;" + Blue + "R 15 17 30 21 8;P 31 34 40 34 40 44;" + W + "O 23.5 27.5 2;O 30 27.5 2;O 36.5 27.5 2;";
            c["contacts"] = Orange + "R 7 4 33 40 6;F#B85A0A;R 7 4 6 40 3;" + W + "O 27 18.5 5.4;D 17.5 26 19 20 180 180;F#1F6FE5;R 41 9 3 8 1.5;F#2DBE6C;R 41 20 3 8 1.5;F#D9368B;R 41 31 3 8 1.5;";
            c["restore"] = Round(Green) + Line + "3.6;A 13 13 22 22 -150 300;L 24 17 24 24 29 27;S-;" + W + "P 9 14 20 14 14 23;";
            c["cards"] = "B#FF9C82,#DF4A32;R 5 6 26 35 4;" + Light + "R 17 8 26 36 4;F#E8483C;P 30 17 37 26 30 35 23 26;";
            c["mine"] = Slate + "R 4 4 40 40 8;F-;S#1A2338,3;L 24 10 24 38;L 10 24 38 24;L 14 14 34 34;L 34 14 14 34;S-;F#1A2338;O 24 24 10;F#B0FFFFFF;O 20.5 20.5 2.8;";
            c["pinball"] = "B#EEF3FB,#66768F;O 24 24 20;F#C0FFFFFF;E 12 9 14 9;";
            c["transfer"] = Tile(Teal) + W + "P 10 16 27 16 27 10.5 38 18.5 27 26.5 27 21 10 21;P 38 27 21 27 21 21.5 10 29.5 21 37.5 21 32 38 32;";
            c["update"] = Round(Teal) + Line + "3.8;A 13.5 13.5 21 21 -20 -150;A 13.5 13.5 21 21 160 -150;S-;" + W + "P 8.6 23.4 19 23.4 13.4 31;P 29 24.6 39.4 24.6 34.4 17;";
            c["app"] = Light + "R 4 6 40 36 6;" + Blue + "R 4 6 40 10 6;R 4 11 40 5 0;" + W + "O 9.6 11 1.6;O 14.6 11 1.6;F#B4C3DC;R 9 21 12 15 2.4;R 25 21 14 2.6 1.3;R 25 27 14 2.6 1.3;R 25 33 9 2.6 1.3;";
            c["setup"] = Grey + "P 24 3 44 12 24 21 4 12;" + "B#FFC25C,#F0961E;P 4 13 23 22 23 45 4 35;" + "B#F0961E,#C96A0C;P 44 13 25 22 25 45 44 35;";
            c["script"] = Dark + "R 5 5 38 38 7;" + "F-;S#FFFFFF,3;L 12 16 18 21 12 26;S#5EE08D,3;L 21 31 34 31;";
            c["tools"] = c["admin"];

            // Documents: a page with a coloured mark
            Doc(c, "file", "F#C3D0E5;R 14 19 20 2.6 1.3;R 14 26 20 2.6 1.3;R 14 33 13 2.6 1.3;");
            Doc(c, "text", "F#7F97C2;R 14 18 20 2.6 1.3;R 14 24 20 2.6 1.3;R 14 30 20 2.6 1.3;R 14 36 12 2.6 1.3;");
            Badge(c, "word", Deep, "F-;S#FFFFFF,2.6;L 8 27.5 11 37.5 14 29.5 17 37.5 20 27.5;"); Badge(c, "sheet", Green, "F-;S#FFFFFF,2.8;L 9.5 27.5 18.5 37.5;L 18.5 27.5 9.5 37.5;"); Badge(c, "slides", "B#FFA06B,#D8481F;", "F-;S#FFFFFF,2.8;L 11 38 11 27.5 15 27.5;A 11.6 27.5 6.6 6 -90 180;L 15 33.5 11 33.5;");
            Badge(c, "pdf", Red, "F-;S#FFFFFF,2.2;C 8 37 14 32 15 28 14 26;C 14 26 12.6 30 16 35 20.6 34;C 8 37 12 34 17 33 20.6 34;"); Badge(c, "code", "B#8C6BFF,#4B2FC0;", "F-;S#FFFFFF,2.6;L 11.6 28 7.8 32.5 11.6 37;L 16.4 28 20.2 32.5 16.4 37;"); Badge(c, "gear", Slate, "F-;S#FFFFFF,3;O 14 32.5 3.2;S#FFFFFF,2.4;L 14 26 14 27.6;L 14 37.4 14 39;L 7.5 32.5 9.1 32.5;L 18.9 32.5 20.5 32.5;");
            Badge(c, "font", Deep, "F-;S#FFFFFF,2.8;L 8.6 38 14 27 19.4 38;L 10.8 34.4 17.2 34.4;"); Badge(c, "web", Blue, "F-;S#FFFFFF,2;O 14 32.5 6;L 8 32.5 20 32.5;E 11.4 26.5 5.2 12;"); Badge(c, "audio", Pink, "F#FFFFFF;O 11.4 36.4 2.4;O 18 35 2.4;P 12.2 28 20.4 26.4 20.4 29.4 13.8 30.8 13.8 36 12.2 36;R 18.8 27 1.6 8 0;"); Badge(c, "video", Purple, "F#FFFFFF;P 11 27.4 20 32.5 11 37.6;");
            c["image"] = Light + "R 4 6 40 36 6;B#8ED6FF,#D6F1FF;R 8 10 32 28 3;F#FFB732;O 31 17.4 3.4;F#2DBE6C;P 8 36 18 21 28 38 10 38;F#1E9A57;P 20 38 29.5 26 40 36 38 38;";
            c["help-file"] = Page + Blue + "O 24 28 10;" + Line + "2.8;A 20.4 21.6 7.2 7 170 210;L 24.8 28.4 24 29.6 24 30.6;S-;" + W + "O 24 34.2 1.7;";
        }
        static void Doc(Dictionary<string, string> c, string n, string mark) { c[n] = Page + mark; }
        static void Badge(Dictionary<string, string> c, string n, string fill, string mark) { c[n] = Page + "F#C3D0E5;R 26 20 9 2.4 1.2;R 26 26 9 2.4 1.2;R 26 32 9 2.4 1.2;R 26 38 9 2.4 1.2;" + fill + "R 2.5 21 23 23 5.5;" + mark; }

        /// <summary>Which drawing stands for one of Windows' own programs.</summary>
        static readonly Dictionary<string, string> programs = Programs();
        static Dictionary<string, string> Programs()
        {
            Dictionary<string, string> m = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string s in new string[] {
                "notepad:notepad.exe", "wordpad:wordpad.exe write.exe", "calc:calc.exe", "paint:mspaint.exe pbrush.exe", "internet:iexplore.exe", "mail:msimn.exe", "contacts:wab.exe wabmig.exe", "media:wmplayer.exe mplay32.exe mplayer2.exe", "movie:moviemk.exe", "chat:msmsgs.exe", "terminal:cmd.exe command.com ftp.exe telnet.exe",
                "registry:regedit.exe regedt32.exe", "taskmgr:taskmgr.exe perfmon.exe", "mixer:sndvol32.exe", "recorder:sndrec32.exe", "cleanup:cleanmgr.exe", "defrag:dfrg.msc", "charmap:charmap.exe", "search:magnify.exe", "narrator:narrator.exe", "keyboard:osk.exe", "remote:mstsc.exe", "phone:hypertrm.exe dialer.exe", "accessibility:accwiz.exe utilman.exe",
                "restore:rstrui.exe", "system:msinfo32.exe winver.exe dxdiag.exe", "transfer:migwiz.exe", "update:wupdmgr.exe wuauclt.exe mobsync.exe", "help:helpctr.exe winhlp32.exe hh.exe", "folder:explorer.exe", "control:control.exe rundll32.exe", "archive:ntbackup.exe", "security:wscntfy.exe wscui.cpl", "admin:mmc.exe compmgmt.msc comexp.msc", "gear:services.msc", "hardware:devmgmt.msc", "drive:diskmgmt.msc", "recent:eventvwr.msc eventvwr.exe", "users:lusrmgr.msc nusrmgr.cpl", "firewall:firewall.cpl", "connect:conf.exe icwconn1.exe inetwiz.exe",
                "cards:sol.exe freecell.exe spider.exe mshearts.exe", "mine:winmine.exe", "pinball:pinball.exe", "game:bckgzm.exe chkrzm.exe hrtzzm.exe rvsezm.exe shvlzm.exe", "fonts:eudcedit.exe fontview.exe", "clock:timedate.cpl", "sound:mmsys.cpl", "display:desk.cpl", "programs:appwiz.cpl", "mouse:main.cpl", "power:powercfg.cpl", "region:intl.cpl", "network:ncpa.cpl", "printers:wiaacmgr.exe", "tasks:tasks" })
            { string[] f = s.Split(':'); foreach (string e in f[1].Split(' ')) m[e] = f[0]; }
            return m;
        }
        /// <summary>The drawing for a window of one of Windows' own programs, worked out once per process.</summary>
        static readonly Dictionary<int, string> running = new Dictionary<int, string>(); static int since;
        public static string ForWindow(IntPtr h)
        {
            int pid; Native.GetWindowThreadProcessId(h, out pid); if (pid == 0) return null; string v; lock (running) if (Environment.TickCount - since > 300000) { running.Clear(); since = Environment.TickCount; } else if (running.TryGetValue(pid, out v)) return v;
            try { using (System.Diagnostics.Process p = System.Diagnostics.Process.GetProcessById(pid)) { string n = p.ProcessName.ToLowerInvariant(); if (n == "mmc" || n == "rundll32" || n == "xperienceme" || n == "control") v = null; else v = ForProgram(p.MainModule.FileName); } } // those three show many different things
            catch (ArgumentException) { v = null; } catch (InvalidOperationException) { v = null; } catch (System.ComponentModel.Win32Exception) { v = null; }
            lock (running) { if (running.Count > 300) running.Clear(); running[pid] = v; } return v;
        }
        public static string ForProgram(string file)
        {
            if (string.IsNullOrEmpty(file)) return null; string v, n; try { n = System.IO.Path.GetFileName(file); } catch (ArgumentException) { return null; }
            if (!programs.TryGetValue(n, out v)) return null;
            if (file.IndexOf('\\') < 0) return v; // a bare name: Windows finds its own first
            // Somebody else's program may share a name, so only the copies Windows installed count.
            string low = file.ToLowerInvariant(), win = (Environment.GetEnvironmentVariable("SystemRoot") ?? "").ToLowerInvariant();
            if (win.Length > 0 && low.StartsWith(win + "\\")) return v;
            foreach (string d in new string[] { "\\internet explorer\\", "\\outlook express\\", "\\windows media player\\", "\\movie maker\\", "\\messenger\\", "\\windows nt\\", "\\netmeeting\\", "\\msn gaming zone\\", "\\msinfo\\" }) if (low.IndexOf(d) > 0) return v;
            return null;
        }
    }
}
