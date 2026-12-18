// Retro95 - 16-color pixel-art icons, drawn from little character maps (16 x 16, doubled for large icons).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

namespace Retro95
{
    internal static class Icons
    {
        static readonly Dictionary<char, Color> pal = new Dictionary<char, Color>
        {
            { 'k', Color.Black }, { 'w', Color.White }, { 'g', Color.FromArgb(192, 192, 192) }, { 'd', Color.FromArgb(128, 128, 128) },
            { 'r', Color.Red }, { 'R', Color.FromArgb(128, 0, 0) }, { 'y', Color.Yellow }, { 'Y', Color.FromArgb(128, 128, 0) },
            { 'b', Color.Blue }, { 'B', Color.FromArgb(0, 0, 128) }, { 'c', Color.Cyan }, { 'C', Color.FromArgb(0, 128, 128) },
            { 'l', Color.Lime }, { 'G', Color.FromArgb(0, 128, 0) }, { 'm', Color.Magenta }, { 'M', Color.FromArgb(128, 0, 128) },
        };

        static readonly Dictionary<string, string[]> maps = new Dictionary<string, string[]>
        {
            { "computer", new[] {
                "................",
                ".kkkkkkkkkkkkk..",
                ".kgggggggggggdk.",
                ".kgdddddddddwdk.",
                ".kgdCCCCCCCkwdk.",
                ".kgdCcCCCCCkwdk.",
                ".kgdCCCCCCCkwdk.",
                ".kgdCCCCCCCkwdk.",
                ".kgdkkkkkkkkwdk.",
                ".kgwwwwwwwwwwdk.",
                ".kddddddddddddk.",
                "..kkkkkkkkkkkk..",
                ".kwwwwwwwwwwwwk.",
                ".kwggggggggGlgk.",
                ".kddddddddddddk.",
                ".kkkkkkkkkkkkkk." } },
            { "folder", new[] {
                "................",
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "YYYYYYYYYYYYYYYk",
                ".kkkkkkkkkkkkkkk",
                "................" } },
            { "folderopen", new[] {
                "................",
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYY..",
                "Ywyyyyyyyyyyyyk.",
                "Ywyyyyyyyyyyyyk.",
                "YwyyYYYYYYYYYYYY",
                "YwyYwwwwwwwwwwwk",
                "YwYwyyyyyyyyyyk.",
                "YYwyyyyyyyyyyyk.",
                "YYwyyyyyyyyyyk..",
                "Ywyyyyyyyyyyyk..",
                "YYYYYYYYYYYYYk..",
                ".kkkkkkkkkkkkk..",
                "................" } },
            { "document", new[] {
                "..kkkkkkkkk.....",
                "..kwwwwwwwkk....",
                "..kwwwwwwwkwk...",
                "..kwkkkkwwkkkk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkkkwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkkkwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkkkwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kkkkkkkkkkkk..",
                "................" } },
            { "blank", new[] {
                "..kkkkkkkkk.....",
                "..kwwwwwwwkk....",
                "..kwwwwwwwkwk...",
                "..kwwwwwwwkkkk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kkkkkkkkkkkk..",
                "................" } },
            { "recycle", new[] {
                "................",
                "................",
                "...kkkkkkkkkk...",
                "..kwgggggggggk..",
                "..kkkkkkkkkkkk..",
                "..kwdgwdgwdgdk..",
                "..kwdgwdgwdgdk..",
                "...kwdgwdgwdk...",
                "...kwdgwdgwdk...",
                "...kwdgwdgwdk...",
                "...kwdgwdgwdk...",
                "...kwdgwdgwdk...",
                "....kwdgwdgk....",
                "....kwdgwdgk....",
                "....kkkkkkkk....",
                "................" } },
            { "recyclefull", new[] {
                ".....wwwk.......",
                "...kwwwwwkyyk...",
                "..kwwkwwwkyyyk..",
                "..kwggwgggyggk..",
                "..kkkkkkkkkkkk..",
                "..kwdgwdgwdgdk..",
                "..kwdgwdgwdgdk..",
                "...kwdgwdgwdk...",
                "...kwdgwdgwdk...",
                "...kwdgwdgwdk...",
                "...kwdgwdgwdk...",
                "...kwdgwdgwdk...",
                "....kwdgwdgk....",
                "....kwdgwdgk....",
                "....kkkkkkkk....",
                "................" } },
            { "drive", new[] {
                "................",
                "................",
                "................",
                "................",
                "................",
                "..kkkkkkkkkkkk..",
                ".kwwwwwwwwwwwwk.",
                ".kwggggggggggdk.",
                ".kwgdddddddgddk.",
                ".kwggggggggGldk.",
                ".kddddddddddddk.",
                "..kkkkkkkkkkkk..",
                "................",
                "................",
                "................",
                "................" } },
            { "cdrom", new[] {
                "................",
                ".....kkkkkk.....",
                "...kkwwwcwwkk...",
                "..kwwwwwcwwmwk..",
                ".kwwwwwwcwmwwwk.",
                ".kwwwwwkkkwwwwk.",
                "kwwwwwk..kwwwwwk",
                "kyyyyyk..kcccccw",
                "kwwwwwkkkkwwwwwk",
                "kwwwwgwwwwgwwwwk",
                ".kwwmwgwwwgwwwk.",
                ".kwmwwwgwwwgwwk.",
                "..kwwwwgwwwwwk..",
                "...kkwwwgwwkk...",
                ".....kkkkkk.....",
                "................" } },
            { "floppy", new[] {
                "................",
                "kkkkkkkkkkkkkkk.",
                "kBBwwwwwwwwwBBk.",
                "kBBwkkkkkkkwBBk.",
                "kBBwwwwwwwwwBBk.",
                "kBBwkkkkkkkwBBk.",
                "kBBwwwwwwwwwBBk.",
                "kBBBBBBBBBBBBBk.",
                "kBBBBBBBBBBBBBk.",
                "kBBBggggggggBBk.",
                "kBBBgBBgggggBBk.",
                "kBBBgBBgggggBBk.",
                "kBBBgBBgggggBBk.",
                "kBBBggggggggBBk.",
                ".kkkkkkkkkkkkkk.",
                "................" } },
            { "netdrive", new[] {
                "................",
                "................",
                "................",
                "..kkkkkkkkkkkk..",
                ".kwwwwwwwwwwwwk.",
                ".kwggggggggggdk.",
                ".kwgdddddddgddk.",
                ".kwggggggggGldk.",
                ".kddddddddddddk.",
                "..kkkkkkkkkkkk..",
                ".......kk.......",
                ".......kk.......",
                "kkkkkkkkkkkkkkkk",
                "kkkkkkkkkkkkkkkk",
                "................",
                "................" } },
            { "control", new[] {
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "Ywyykkkkkkkkkyyk",
                "YwyykgggggggkYyk",
                "YwyykgCCCCCgkyyk",
                "YwyykgCCCCCgkyyk",
                "YwyykgggggggkYyk",
                "Ywyykkkkkkkkkyyk",
                "Ywyyyykgggkyyyyk",
                "Ywyyykkkkkkkyyyk",
                "Ywyyyyyyyyyyyyyk",
                "YYYYYYYYYYYYYYYk",
                ".kkkkkkkkkkkkkkk",
                "................" } },
            { "printers", new[] {
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "Ywyyyyykkkkkyyyk",
                "Ywyyyyykwwwkyyyk",
                "Ywyyykkkkkkkkkyk",
                "Ywyykggggggggdkk",
                "YwyykgggggggGdkk",
                "Ywyykddddddddkyk",
                "Ywyyykwwwwwwkyyk",
                "Ywyyykkkkkkkkyyk",
                "Ywyyyyyyyyyyyyyk",
                "YYYYYYYYYYYYYYYk",
                ".kkkkkkkkkkkkkkk",
                "................" } },
            { "printer", new[] {
                "................",
                "................",
                ".....kkkkkk.....",
                ".....kwwwwk.....",
                ".....kwkkwk.....",
                "...kkkkkkkkkk...",
                "..kgggggggggdk..",
                ".kwwwwwwwwwwwdk.",
                ".kwgggggggGlgdk.",
                ".kwggggggggggdk.",
                ".kddddddddddddk.",
                "..kkkwwwwwwkkk..",
                "....kwkkkkwk....",
                "....kwwwwwwk....",
                "....kkkkkkkk....",
                "................" } },
            { "display", new[] {
                "................",
                ".kkkkkkkkkkkkkk.",
                ".kgggggggggggdk.",
                ".kgkkkkkkkkkkdk.",
                ".kgkbbbbbbbbkdk.",
                ".kgkbbyybbbbkdk.",
                ".kgkbbyybbbbkdk.",
                ".kgkbbbbGGbbkdk.",
                ".kgkGGGGGGGGkdk.",
                ".kgkkkkkkkkkkdk.",
                ".kgggggggggGgdk.",
                ".kkkkkkkkkkkkkk.",
                ".....kgggdk.....",
                "...kkkkkkkkkk...",
                "...kgggggggdk...",
                "...kkkkkkkkkk..." } },
            { "clock", new[] {
                "................",
                ".....kkkkkk.....",
                "...kkwwwwwwkk...",
                "..kwwwwkwwwwwk..",
                ".kwwwwwkwwwwwwk.",
                ".kwwwwwkwwwwwwk.",
                "kwwwwwwkwwwwwwwk",
                "kwkwwwwkwwwwwkwk",
                "kwwwwwwwkkkwwwwk",
                "kwwwwwwwwwwwwwwk",
                ".kwwwwwwwwwwwwk.",
                ".kwwwwwwwwwwwwk.",
                "..kwwwwwkwwwwk..",
                "...kkwwwwwwkk...",
                ".....kkkkkk.....",
                "................" } },
            { "mouse", new[] {
                "................",
                "......kkkk......",
                ".....kgwgdk.....",
                "....kkkkkkkk....",
                "...kwgkwgkwgk...",
                "...kwgkwgkwgk...",
                "...kddkddkddk...",
                "...kkkkkkkkkk...",
                "...kwggggggdk...",
                "...kwggggggdk...",
                "...kwggggggdk...",
                "...kwggggggdk...",
                "...kwggggggdk...",
                "....kwggggdk....",
                ".....kkkkkk.....",
                "................" } },
            { "keyboard", new[] {
                "................",
                "................",
                "................",
                "................",
                "kkkkkkkkkkkkkkkk",
                "kwwwwwwwwwwwwwdk",
                "kwkdkdkdkdkdkgdk",
                "kwggggggggggggdk",
                "kwkdkdkdkdkdkgdk",
                "kwggggggggggggdk",
                "kwgkdkddddddkgdk",
                "kddddddddddddddk",
                "kkkkkkkkkkkkkkkk",
                "................",
                "................",
                "................" } },
            { "sound", new[] {
                "................",
                "........kk......",
                ".......kgk...k..",
                "......kggk....k.",
                ".....kgggk.k..k.",
                "kkkkkggggk..k..k",
                "kwwkgggggk..k..k",
                "kwgkgggggk..k..k",
                "kwgkgggggk..k..k",
                "kddkgggggk..k..k",
                "kkkkkggggk.k..k.",
                ".....kgggk....k.",
                "......kggk...k..",
                ".......kgk......",
                "........kk......",
                "................" } },
            { "fonts", new[] {
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "YwyyyyyyyyyyyyykK",
                "Ywyyyyykyyyyyyyk",
                "Ywyyyykkkyyyyyyk",
                "Ywyyyykykyyyyyyk",
                "Ywyyykkykkyyyyyk",
                "Ywyyykkkkkyyyyyk",
                "Ywyykkyyykkyyyyk",
                "Ywykkkkykkkkyyyk",
                "Ywyyyyyyyyyyyyyk",
                "YYYYYYYYYYYYYYYk",
                ".kkkkkkkkkkkkkkk",
                "................" } },
            { "network", new[] {
                "................",
                "kkkkkkk.........",
                "kgggggk.........",
                "kgbbbgk..kkkkkkk",
                "kgbbbgk..kgggggk",
                "kgggggk..kgbbbgk",
                "kkkkkkk..kgbbbgk",
                "..kkk....kgggggk",
                "kkkkkkk..kkkkkkk",
                "kdddddk....kkk..",
                "kkkkkkk..kkkkkkk",
                "...k.....kdddddk",
                "...k.....kkkkkkk",
                "...k.......k....",
                "kkkkkkkkkkkkkkkk",
                "................" } },
            { "system", new[] {
                "................",
                ".kkkkkkkkkkkkk..",
                ".kgggggggggggdk.",
                ".kgdddddddddwdk.",
                ".kgdCCCCCCCkwdk.",
                ".kgdCyyyyCCkwdk.",
                ".kgdCykkyCCkwdk.",
                ".kgdCyyyyCCkwdk.",
                ".kgdkkkkkkkkwdk.",
                ".kgwwwwwwwwwwdk.",
                ".kddddddddddddk.",
                "..kkkkkkkkkkkk..",
                ".kwwwwwwwwwwwwk.",
                ".kwggggggggGlgk.",
                ".kddddddddddddk.",
                ".kkkkkkkkkkkkkk." } },
            { "programs", new[] {
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "Ywyyyyyyyyyyyyyk",
                "Ywyykkkkkkkkkyyk",
                "YwyykBBBBBBBkyyk",
                "Ywyykwwwwwwwkyyk",
                "Ywyykwwwwwwwkyyk",
                "Ywyykwwwwwwwkyyk",
                "Ywyykkkkkkkkkyyk",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "YYYYYYYYYYYYYYYk",
                ".kkkkkkkkkkkkkkk",
                "................" } },
            { "app", new[] {
                "................",
                "................",
                "kkkkkkkkkkkkkkkk",
                "kBBBBBBBBBBBgkgk",
                "kkkkkkkkkkkkkkkk",
                "kwwwwwwwwwwwwwwk",
                "kwwwwwwwwwwwwwwk",
                "kwwwwwwwwwwwwwwk",
                "kwwwwwwwwwwwwwwk",
                "kwwwwwwwwwwwwwwk",
                "kwwwwwwwwwwwwwwk",
                "kwwwwwwwwwwwwwwk",
                "kwwwwwwwwwwwwwwk",
                "kkkkkkkkkkkkkkkk",
                "................",
                "................" } },
            { "notepad", new[] {
                "...k.k.k.k.k....",
                "..kkkkkkkkkkk...",
                "..kwkwkwkwkwk...",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkkwwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkkkwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkkkwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kkkkkkkkkkkk..",
                "................" } },
            { "write", new[] {
                "..kkkkkkkkkk....",
                "..kwwwwwwwwkk...",
                "..kwbbbwwwwkwk..",
                "..kwbwbwwwwkkkk.",
                "..kwbbbwwwwwwwk.",
                "..kwbwbwkkkkkwk.",
                "..kwbbbwwwwwwwk.",
                "..kwwwwwkkkkkwk.",
                "..kwkkkkwwwwwwk.",
                "..kwwwwwwwwwwwk.",
                "..kwrrkkkkkkkwk.",
                "..kwwwwwwwwwwwk.",
                "..kwkkkkkkkwwwk.",
                "..kwwwwwwwwwwwk.",
                "..kkkkkkkkkkkkk.",
                "................" } },
            { "paint", new[] {
                "................",
                "......kkkkk.....",
                "....kkwwwwwkk...",
                "...kwrrwwwwwwk..",
                "..kwwrrwwwbbwwk.",
                "..kwwwwwwwbbwwk.",
                ".kwyywwwwwwwwwk.",
                ".kwyywwwkkwwwwk.",
                ".kwwwwwkkkkwwk..",
                ".kwlllwwkkwwwk..",
                ".kwlllwwwwwwk...",
                "..kwwwwmmwwk....",
                "...kkwwmmwk.....",
                ".....kkwwk......",
                ".......kk.......",
                "................" } },
            { "calc", new[] {
                "..kkkkkkkkkkk...",
                "..kgggggggggdk..",
                "..kgkkkkkkkgdk..",
                "..kgkClCCClgdk..",
                "..kgkkkkkkkgdk..",
                "..kgggggggggdk..",
                "..kgkwkwkwkrdk..",
                "..kgggggggggdk..",
                "..kgkwkwkwkwdk..",
                "..kgggggggggdk..",
                "..kgkwkwkwkwdk..",
                "..kgggggggggdk..",
                "..kgkwkwkwkwdk..",
                "..kgggggggggdk..",
                "..kddddddddddk..",
                "..kkkkkkkkkkkk.." } },
            { "mines", new[] {
                "................",
                ".......k........",
                ".......k........",
                "...k.kkkkk.k....",
                "....kkkkkkk.....",
                "...kkwwkkkkk....",
                "...kkwwkkkkk....",
                ".kkkkkkkkkkkkk..",
                "...kkkkkkkkk....",
                "...kkkkkkkkk....",
                "....kkkkkkk.....",
                "...k.kkkkk.k....",
                ".......k........",
                ".......k........",
                "................",
                "................" } },
            { "dos", new[] {
                "................",
                "kkkkkkkkkkkkkkkk",
                "kBBBBBBBBBBBgkgk",
                "kkkkkkkkkkkkkkkk",
                "kkkkkkkkkkkkkkkk",
                "kwwwkkkkkkkkkkkk",
                "kwkwkkkkkkkkkkkk",
                "kwkwkwwwkwwwkkkk",
                "kwkwkwkwkwkkkkkk",
                "kwwwkwkwkwwwkkkk",
                "kkkkkwkwkkkwkkkk",
                "kkkkkwwwkwwwkkkk",
                "kkkkkkkkkkkkkwwk",
                "kkkkkkkkkkkkkkkk",
                "................",
                "................" } },
            { "explorer", new[] {
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyyykkkkyyyyk",
                "YwyyyykwcwwkyyYk",
                "Ywyyyykcwwwkyyyk",
                "Ywyyyykwwwwkyyyk",
                "Ywyyyyykkkkkyyyk",
                "Ywyyyyyyyyykkyyk",
                "Ywyyyyyyyyyykkyk",
                "YYYYYYYYYYYYYkkk",
                ".kkkkkkkkkkkkkkk",
                "................" } },
            { "find", new[] {
                "................",
                "...kkkkk........",
                "..kwwwwwk.......",
                ".kwcwwwwwk......",
                ".kcwwwwwwk......",
                ".kwwwwwwwk......",
                ".kwwwwwwwk......",
                ".kwwwwwwwk......",
                "..kwwwwwk.......",
                "...kkkkkdk......",
                "........kdk.....",
                ".........kdk....",
                "..........kdk...",
                "...........kdk..",
                "............kk..",
                "................" } },
            { "help", new[] {
                "................",
                "...kkkkkkkkkk...",
                "..kBBBBBBBBBk...",
                "..kBBwwwwBBBkk..",
                "..kBwBBBBwBBkwk.",
                "..kBBBBBBwBBkwk.",
                "..kBBBBBwBBBkwk.",
                "..kBBBBwBBBBkwk.",
                "..kBBBBwBBBBkwk.",
                "..kBBBBBBBBBkwk.",
                "..kBBBBwBBBBkwk.",
                "..kBBBBBBBBBkwk.",
                "..kkkkkkkkkkkwk.",
                "...kwwwwwwwwwwk.",
                "....kkkkkkkkkkk.",
                "................" } },
            { "run", new[] {
                "................",
                "kkkkkkkkkkkkkkkk",
                "kBBBBBBBBBBBBBBk",
                "kkkkkkkkkkkkkkkk",
                "kggggggggggggggk",
                "kggggggggkkgkggk",
                "kgggggggkggkgkgk",
                "kggggkkkkgggkkgk",
                "kgggkgggggggkkgk",
                "kggkgggggggkkkgk",
                "kgkggggggggggggk",
                "kggggggggggggggk",
                "kgkkkkkkkkkkkkgk",
                "kggggggggggggggk",
                "kkkkkkkkkkkkkkkk",
                "................" } },
            { "shutdown", new[] {
                "................",
                ".kkkkkkkkkkkkk..",
                ".kgggggggggggdk.",
                ".kgdddddddddwdk.",
                ".kgdkkkkkkkkwdk.",
                ".kgdkkkkkkkkwdk.",
                ".kgdkkkkkkkkwdk.",
                ".kgdkkkkkkkkwdk.",
                ".kgdkkkkkkkkwdk.",
                ".kgwwwwwwwwwwdk.",
                ".kddddddddddddk.",
                "..kkkkkkkkkkkk..",
                ".kwwwwwwwwwwwwk.",
                ".kwgggggggggRgk.",
                ".kddddddddddddk.",
                ".kkkkkkkkkkkkkk." } },
            { "settings", new[] {
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyyykkyyyyyyyk",
                "Ywyyykgdkyyyyyyk",
                "Ywyyykgdkyyyyyyk",
                "Ywyyyykgdkyyyyyk",
                "Ywyyyyykgdkkyyyk",
                "Ywyyyyyykgddkyyk",
                "Ywyyyyyyykddkyyk",
                "Ywyyyyyyyykkyyyk",
                "YYYYYYYYYYYYYYYk",
                ".kkkkkkkkkkkkkkk",
                "................" } },
            { "documents", new[] {
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "Ywyyyyyyyyyyyyyk",
                "Ywyyykkkkkkyyyyk",
                "Ywyyykwwwwkkyyyk",
                "Ywyyykwkkwwkyyyk",
                "Ywyyykwwwwwkyyyk",
                "Ywyyykwkkkwkyyyk",
                "Ywyyykwwwwwkyyyk",
                "Ywyyykkkkkkkyyyk",
                "Ywyyyyyyyyyyyyyk",
                "YYYYYYYYYYYYYYYk",
                ".kkkkkkkkkkkkkkk",
                "................" } },
            { "taskbar", new[] {
                "................",
                ".kkkkkkkkkkkkkk.",
                ".kCCCCCCCCCCCCk.",
                ".kCCwwwCCCCCCCk.",
                ".kCCwBwCCCCCCCk.",
                ".kCCwwwCCCCCCCk.",
                ".kCCCCCCCCCCCCk.",
                ".kCCCCCCCCCCCCk.",
                ".kCCCCCCCCCCCCk.",
                ".kwwwwwwwwwwwwk.",
                ".kwkkwkwwwwwgwk.",
                ".kggggggggggggk.",
                ".kkkkkkkkkkkkkk.",
                "................",
                "................",
                "................" } },
            { "logo", new[] {
                "................",
                "................",
                "..kkkkkkkkkkkk..",
                "..krrrrrklllllk.",
                "..krrrrrklllllk.",
                "..krrrrrklllllk.",
                "..krrrrrklllllk.",
                "..krrrrrklllllk.",
                "..kkkkkkkkkkkkk.",
                "..kbbbbbkyyyyyk.",
                "..kbbbbbkyyyyyk.",
                "..kbbbbbkyyyyyk.",
                "..kbbbbbkyyyyyk.",
                "..kbbbbbkyyyyyk.",
                "..kkkkkkkkkkkkk.",
                "................" } },
            { "up", new[] {
                "................",
                "................",
                "..YYYYY.........",
                ".YyyyyyY........",
                "YwwwwwwwYYYYYYY.",
                "Ywyyyyykyyyyyyyk",
                "Ywyyyykkkyyyyyyk",
                "Ywyyykkkkkyyyyyk",
                "Ywyyyyykyyyyyyyk",
                "Ywyyyyykyyyyyyyk",
                "Ywyyyyykkkkkyyyk",
                "Ywyyyyyyyyyyyyyk",
                "YYYYYYYYYYYYYYYk",
                ".kkkkkkkkkkkkkkk",
                "................",
                "................" } },
            { "cut", new[] {
                "................",
                "................",
                "...k.....k......",
                "...k.....k......",
                "...k.....k......",
                "...kk...kk......",
                "....k...k.......",
                "....kk.kk.......",
                ".....kkk........",
                "......k.........",
                "....BBkBB.......",
                "...B..B..B......",
                "..B...B...B.....",
                "..B...B...B.....",
                "...BBB.BBB......",
                "................" } },
            { "copy", new[] {
                "kkkkkk..........",
                "kwwwwkk.........",
                "kwkkwkwk........",
                "kwwwwkkkk.......",
                "kwkkkkkkkkk.....",
                "kwwwwkwwwwkk....",
                "kwkkkkwkkwkwk...",
                "kwwwwkwwwwkkkk..",
                "kwkkkkwkkkkkwk..",
                "kwwwwkwwwwwwwk..",
                "kkkkkkwkkkkkwk..",
                ".....kwwwwwwwk..",
                ".....kwkkkkkwk..",
                ".....kwwwwwwwk..",
                ".....kkkkkkkkk..",
                "................" } },
            { "paste", new[] {
                "................",
                ".....kkkk.......",
                ".kkkkkyykkkk....",
                "kYYkyyyyyykYk...",
                "kYYkkkkkkkkYk...",
                "kYYYYYYYYYYYk...",
                "kYYYYkkkkkkkk...",
                "kYYYYkwwwwwkwk..",
                "kYYYYkwkkkwkkwk.",
                "kYYYYkwwwwwkkkk.",
                "kYYYYkwkkkkkkwk.",
                "kYYYYkwwwwwwwwk.",
                "kYYYYkwkkkkkkwk.",
                "kkkkkkwwwwwwwwk.",
                "......kkkkkkkkk.",
                "................" } },
            { "undo", new[] {
                "................",
                "................",
                "................",
                "...k............",
                "..kk............",
                ".kkkkkkkk.......",
                "kkkkkkkkkkk.....",
                ".kkk......kk....",
                "..kk.......kk...",
                "...k........k...",
                ".............k..",
                ".............k..",
                "............k...",
                "...........k....",
                "................",
                "................" } },
            { "delete", new[] {
                "................",
                "................",
                "..rr......rr....",
                "..rrr....rrr....",
                "...rrr..rrr.....",
                "....rrrrrr......",
                ".....rrrr.......",
                ".....rrrr.......",
                "....rrrrrr......",
                "...rrr..rrr.....",
                "..rrr....rrr....",
                "..rr......rr....",
                "................",
                "................",
                "................",
                "................" } },
            { "props", new[] {
                "................",
                "..kkkkkkkkkkkk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkkkwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwkkkkkkkkwk..",
                "..kwwwwwwwkkkkk.",
                "..kwkkkkkkkwwwk.",
                "..kwwwwwwkwkkwk.",
                "..kkkkkkkkwwwwk.",
                "..........kwwk..",
                "..........kkk...",
                "................",
                "................" } },
            { "vlarge", new[] {
                "................",
                ".bbbbbb..bbbbbb.",
                ".bbbbbb..bbbbbb.",
                ".bbbbbb..bbbbbb.",
                ".bbbbbb..bbbbbb.",
                "................",
                ".kkkkkk..kkkkkk.",
                "................",
                ".bbbbbb..bbbbbb.",
                ".bbbbbb..bbbbbb.",
                ".bbbbbb..bbbbbb.",
                ".bbbbbb..bbbbbb.",
                "................",
                ".kkkkkk..kkkkkk.",
                "................",
                "................" } },
            { "vsmall", new[] {
                "................",
                "................",
                ".bbb.kkkk.bbb.kk",
                ".bbb......bbb...",
                "................",
                ".bbb.kkkk.bbb.kk",
                ".bbb......bbb...",
                "................",
                ".bbb.kkkk.bbb.kk",
                ".bbb......bbb...",
                "................",
                ".bbb.kkkk.bbb.kk",
                ".bbb......bbb...",
                "................",
                "................",
                "................" } },
            { "vlist", new[] {
                "................",
                "................",
                ".bbb.kkkkkkkkk..",
                ".bbb............",
                "................",
                ".bbb.kkkkkkkkk..",
                ".bbb............",
                "................",
                ".bbb.kkkkkkkkk..",
                ".bbb............",
                "................",
                ".bbb.kkkkkkkkk..",
                ".bbb............",
                "................",
                "................",
                "................" } },
            { "vdetails", new[] {
                "................",
                "................",
                ".bbb.kkkk.kk.kk.",
                ".bbb............",
                "................",
                ".bbb.kkkk.kk.kk.",
                ".bbb............",
                "................",
                ".bbb.kkkk.kk.kk.",
                ".bbb............",
                "................",
                ".bbb.kkkk.kk.kk.",
                ".bbb............",
                "................",
                "................",
                "................" } },
            { "newfolder", new[] {
                "...........y....",
                "........y..y..y.",
                "..YYYYY..y.y.y..",
                ".YyyyyyY..yyy...",
                "YwwwwwwwYYyyyyy.",
                "Ywyyyyyyyyyyyy..",
                "Ywyyyyyyyyyyyyk.",
                "Ywyyyyyyyyyyyyk.",
                "Ywyyyyyyyyyyyyk.",
                "Ywyyyyyyyyyyyyk.",
                "Ywyyyyyyyyyyyyk.",
                "Ywyyyyyyyyyyyyk.",
                "YYYYYYYYYYYYYYk.",
                ".kkkkkkkkkkkkkk.",
                "................",
                "................" } },
            { "save", new[] {
                "................",
                "kkkkkkkkkkkkkkk.",
                "kBkwwwwwwwwwkBk.",
                "kBkwwwwwwwwwkBk.",
                "kBkwwwwwwwwwkBk.",
                "kBkwwwwwwwwwkBk.",
                "kBBkkkkkkkkkBBk.",
                "kBBBBBBBBBBBBBk.",
                "kBBkkkkkkkkkBBk.",
                "kBBkgggkgggkBBk.",
                "kBBkgggkgggkBBk.",
                "kBBkgggkgggkBBk.",
                ".kkkkkkkkkkkkkk.",
                "................",
                "................",
                "................" } },
            { "open", new[] {
                "................",
                "................",
                "................",
                "..........kkk...",
                ".........k...k.k",
                "..YYYY.......kk.",
                ".YwwwwY.....kkk.",
                "YwyyyyYYYYYY....",
                "Ywyyyyyyyyyk....",
                "YwyyYYYYYYYYYYk.",
                "YwyYwwwwwwwwwk..",
                "YwYwyyyyyyyyk...",
                "YYwyyyyyyyyk....",
                "YYYYYYYYYYYk....",
                ".kkkkkkkkkk.....",
                "................" } },
            { "new", new[] {
                "..kkkkkkkk......",
                "..kwwwwwwkk.....",
                "..kwwwwwwkwk....",
                "..kwwwwwwkkkk...",
                "..kwwwwwwwwwk...",
                "..kwwwwwwwwwk...",
                "..kwwwwwwwwwk...",
                "..kwwwwwwwwwk...",
                "..kwwwwwwwwwk...",
                "..kwwwwwwwwwk...",
                "..kwwwwwwwwwk...",
                "..kwwwwwwwwwk...",
                "..kkkkkkkkkkk...",
                "................",
                "................",
                "................" } },
            { "image", new[] {
                "..kkkkkkkkk.....",
                "..kwwwwwwwkk....",
                "..kwwwwwwwkwk...",
                "..kwwrrwwwkkkk..",
                "..kwwrrwwwwwwk..",
                "..kwwwwwbbwwwk..",
                "..kwyywwbbwwwk..",
                "..kwyywwwwwwwk..",
                "..kwwwwwGGGwwk..",
                "..kwlllwGGGwwk..",
                "..kwlllwwwwwwk..",
                "..kwwwwwwmmwwk..",
                "..kwwwwwwmmwwk..",
                "..kwwwwwwwwwwk..",
                "..kkkkkkkkkkkk..",
                "................" } },
            { "info", new[] {
                ".....kkkkkk.....",
                "...kkwwwwwwkk...",
                "..kwwwwbbwwwwk..",
                ".kwwwwwbbwwwwwk.",
                ".kwwwwwwwwwwwwk.",
                "kwwwwwbbbwwwwwwk",
                "kwwwwwwbbwwwwwwk",
                "kwwwwwwbbwwwwwwk",
                "kwwwwwwbbwwwwwwk",
                ".kwwwwwbbwwwwwk.",
                ".kwwwwbbbbwwwwk.",
                "..kwwwwwwwwwwk..",
                "...kkwwwwwkkk...",
                ".....kkkwwk.....",
                ".......kwk......",
                "........k......." } },
            { "warning", new[] {
                ".......kk.......",
                "......kyyk......",
                "......kyyk......",
                ".....kyyyyk.....",
                ".....kykkyk.....",
                "....kyykkyyk....",
                "....kyykkyyk....",
                "...kyyykkyyyk...",
                "...kyyykkyyyk...",
                "..kyyyykkyyyyk..",
                "..kyyyyyyyyyyk..",
                ".kyyyyykkyyyyyk.",
                ".kyyyyykkyyyyyk.",
                "kyyyyyyyyyyyyyyk",
                "kkkkkkkkkkkkkkkk",
                "................" } },
            { "question", new[] {
                ".....kkkkkk.....",
                "...kkwwwwwwkk...",
                "..kwwwbbbbwwwk..",
                ".kwwwbbwwbbwwwk.",
                ".kwwwwwwwbbwwwk.",
                "kwwwwwwwbbwwwwwk",
                "kwwwwwwbbwwwwwwk",
                "kwwwwwwbbwwwwwwk",
                "kwwwwwwwwwwwwwwk",
                ".kwwwwwbbwwwwwk.",
                ".kwwwwwbbwwwwwk.",
                "..kwwwwwwwwwwk..",
                "...kkwwwwwkkk...",
                ".....kkkwwk.....",
                ".......kwk......",
                "........k......." } },
            { "error", new[] {
                ".....kkkkkk.....",
                "...kkrrrrrrkk...",
                "..krrrrrrrrrrk..",
                ".krrwwrrrrwwrrk.",
                ".krrwwwrrwwwrrk.",
                "krrrrwwwwwwrrrrk",
                "krrrrrwwwwrrrrrk",
                "krrrrrwwwwrrrrrk",
                "krrrrwwwwwwrrrrk",
                ".krrwwwrrwwwrrk.",
                ".krrwwrrrrwwrrk.",
                "..krrrrrrrrrrk..",
                "...kkrrrrrrkk...",
                ".....kkkkkk.....",
                "................",
                "................" } },
            { "shortcut", new[] {
                "................", "................", "................", "................", "................", "................", "................",
                "kkkkkkkkk.......",
                "kwwwwwwwk.......",
                "kwwkkkkwk.......",
                "kwwwkkkwk.......",
                "kwwkkkkwk.......",
                "kwkkwkkwk.......",
                "kwkkwwwwk.......",
                "kwkwwwwwk.......",
                "kkkkkkkkk......." } },
            { "shortcut_s", new[] {
                "................", "................", "................", "................", "................", "................", "................", "................", "................",
                "kkkkkkk.........",
                "kwwwwwk.........",
                "kwkkkwk.........",
                "kwwkkwk.........",
                "kwkwkwk.........",
                "kkwwwwk.........",
                "kkkkkkk........." } },
            { "themes", new[] {
                "................",
                ".kkkkkkkkkkkkkk.",
                ".kggggggggggggk.",
                ".kgkkkkkkkkkkgk.",
                ".kgkMMMMMyyMkgk.",
                ".kgkMMMyyyyMkgk.",
                ".kgkrrrrrrrrkgk.",
                ".kgkrrYYrrrrkgk.",
                ".kgkYYYYYrYYkgk.",
                ".kgkkkkkkkkkkgk.",
                ".kggggggggggggk.",
                ".kgggggggggglgk.",
                ".kkkkkkkkkkkkkk.",
                ".....kddddk.....",
                "...kkkkkkkkkk...",
                "................" } },
            { "mplayer", new[] {
                "................",
                ".kkkkkkkkkkkkkk.",
                ".kgggggggggggdk.",
                ".kgkkkkkkkkkkdk.",
                ".kgkbbbbbbbbkdk.",
                ".kgkbbBBbbbbkdk.",
                ".kgkbBBBBbbbkdk.",
                ".kgkbbBBbbbbkdk.",
                ".kgkbbbbbbbbkdk.",
                ".kgkkkkkkkkkkdk.",
                ".kgggggggggggdk.",
                ".kgkgkkgkkgkgdk.",
                ".kgggggggggggdk.",
                ".kddddddddddddk.",
                ".kkkkkkkkkkkkkk.",
                "................" } },
            { "sndrec", new[] {
                "................",
                "......kkkk......",
                ".....kddddk.....",
                ".....kdwdgk.....",
                ".....kddddk.....",
                ".....kdwdgk.....",
                ".....kddddk.....",
                "...k.kdwdgk.k...",
                "...k.kddddk.k...",
                "...kk.kkkk.kk...",
                "....kk....kk....",
                ".....kkkkkk.....",
                ".......kk.......",
                ".......kk.......",
                ".....kkkkkk.....",
                "................" } },
            { "book", new[] {
                "................",
                "....kkkkkkkkkk..",
                "...kBBBBBBBBBk..",
                "..kBbbbbbbbbkk..",
                "..kBbbbbbbbbkk..",
                "..kBbbwwwwbbkk..",
                "..kBbbbbbbbbkk..",
                "..kBbbbbbbbbkk..",
                "..kBbbbbbbbbkk..",
                "..kBbbbbbbbbkk..",
                "..kBbbbbbbbbkk..",
                "..kBbbbbbbbbkk..",
                "..kBkkkkkkkkwk..",
                "..kBwwwwwwwwk...",
                "...kkkkkkkkk....",
                "................" } },
            { "bookopen", new[] {
                "................",
                "................",
                "..kkkk....kkkk..",
                ".kwwwwkkkkwwwwk.",
                ".kwkkwwwkwwkkwk.",
                ".kwwwwwwkwwwwwk.",
                ".kwkkkwwkwkkkwk.",
                ".kwwwwwwkwwwwwk.",
                ".kwkkwwwkwwkkwk.",
                ".kwwwwwwkwwwwwk.",
                ".kwkkkwwkwkkkwk.",
                ".kwwwwwkkkwwwwk.",
                ".kkkkkkBBBkkkkk.",
                "kBBBBBBBBBBBBBBk",
                "kkkkkkkkkkkkkkkk",
                "................" } },
            { "helppage", new[] {
                "................",
                "..kkkkkkkkk.....",
                "..kwwwwwwwkk....",
                "..kwwwwwwwkwk...",
                "..kwwbbbwwkkkk..",
                "..kwbwwwbwwwwk..",
                "..kwwwwwbwwwwk..",
                "..kwwwwbwwwwwk..",
                "..kwwwbwwwwwwk..",
                "..kwwwbwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwbwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kwwwwwwwwwwk..",
                "..kkkkkkkkkkkk..",
                "................" } },
            { "lock", new[] {
                "................",
                "......kkkk......",
                ".....kddddk.....",
                "....kdk..kdk....",
                "....kdk..kdk....",
                "....kdk..kdk....",
                "...kkkkkkkkkk...",
                "...kyyyyyyyyk...",
                "...kyYYYYYYyk...",
                "...kyYykkyYyk...",
                "...kyYykkyYyk...",
                "...kyYYkkYYyk...",
                "...kyYYYYYYyk...",
                "...kyyyyyyyyk...",
                "...kkkkkkkkkk...",
                "................" } },
            { "preview", new[] {
                "................",
                "..kkkkkkkkk.....",
                "..kwwwwwwwkk....",
                "..kwkkkkwwkwk...",
                "..kwwwwwwwkkkk..",
                "..kwkkkkkkkwwk..",
                "..kwwwwkkkkwwk..",
                "..kwkkkcwwwkwk..",
                "..kwwwkcwcwwkk..",
                "..kwkkkwccwwkk..",
                "..kwwwwkwwwkkk..",
                "..kwkkkkkkkkkkk.",
                "..kwwwwwwwwwkkkk",
                "..kkkkkkkkkkk.kk",
                "................",
                "................" } },
            { "speakerl", new[] {
                "................", "................", "......k.........", ".....kk.........", "....kyk.........", "kkkkyyk..k......",
                "kYyyyyk...k.....", "kYyyyyk.k..k....", "kYyyyyk..k.k....", "kYyyyyk.k..k....", "kkkkYyk...k.....", "....kYk..k......",
                ".....kk.........", "......k.........", "................", "................" } },
            { "speakerr", new[] {
                "................", "................", ".........k......", ".........kk.....", ".........kyk....", "......k..kyykkkk",
                ".....k...kyyyyYk", "....k..k.kyyyyYk", "....k.k..kyyyyYk", "....k..k.kyyyyYk", ".....k...kyYkkkk", "......k..kYk....",
                ".........kk.....", ".........k......", "................", "................" } },
            { "access", new[] {
                "................",
                ".......kkk......",
                "......kbbbk.....",
                "......kbbbk.....",
                ".......kkk......",
                "..kkkkkkkkkkkk..",
                "..kbbbbbbbbbbk..",
                "..kkkkkbbkkkkk..",
                "......kbbk......",
                "......kbbk......",
                ".....kbbbbk.....",
                "....kbbkkbbk....",
                "...kbbk..kbbk...",
                "...kbk....kbk...",
                "...kk......kk...",
                "................" } },
            { "regional", new[] {
                "................",
                ".....kkkkkk.....",
                "...kkbbGGbbkk...",
                "..kbbGGGGbbbbk..",
                ".kbbGGGGGbbbbbk.",
                ".kbbbGGGbbbGGbk.",
                "kbbbbbGGbbGGGGbk",
                "kbbbbbbGbbGGGGbk",
                "kbbbbbbbbbbGGbbk",
                "kbbbbbbbbbbbbbbk",
                ".kbbbbGGbbbbbbk.",
                ".kbbbGGGGbbbbbk.",
                "..kbbbGGGbbbbk..",
                "...kkbbbbbbkk...",
                ".....kkkkkk.....",
                "................" } },
            { "power", new[] {
                "................",
                "................",
                "......kkk.......",
                "......kyk.......",
                ".....kyyk.......",
                ".....kyk........",
                "....kyyk........",
                "....kyyykkkk....",
                "...kyyyyyyyk....",
                "...kkkkkyyk.....",
                ".......kyk......",
                "......kyyk......",
                "......kyk.......",
                ".....kyk........",
                ".....kk.........",
                "................" } },
            { "bold", new[] {
                "................", "................", "...kkkkkkk......", "....kkk..kk.....", "....kkk..kk.....",
                "....kkk..kk.....", "....kkkkkk......", "....kkk..kkk....", "....kkk...kk....", "....kkk...kk....",
                "....kkk..kkk....", "...kkkkkkkk.....", "................", "................", "................", "................" } },
            { "italic", new[] {
                "................", "................", "......kkkkk.....", "........kk......", "........kk......",
                ".......kk.......", ".......kk.......", "......kk........", "......kk........", ".....kk.........",
                ".....kk.........", "...kkkkk........", "................", "................", "................", "................" } },
            { "underline", new[] {
                "................", "................", "...kkk...kkk....", "....k.....k.....", "....k.....k.....",
                "....k.....k.....", "....k.....k.....", "....k.....k.....", "....k.....k.....", ".....k...k......",
                "......kkk.......", "................", "...kkkkkkkkk....", "................", "................", "................" } },
            { "aleft", new[] {
                "................", "................", "kkkkkkkkkkkk....", "................", "kkkkkkkk........",
                "................", "kkkkkkkkkkkk....", "................", "kkkkkkkk........", "................",
                "kkkkkkkkkkkk....", "................", "kkkkkkkk........", "................", "................", "................" } },
            { "acenter", new[] {
                "................", "................", "..kkkkkkkkkkkk..", "................", "....kkkkkkkk....",
                "................", "..kkkkkkkkkkkk..", "................", "....kkkkkkkk....", "................",
                "..kkkkkkkkkkkk..", "................", "....kkkkkkkk....", "................", "................", "................" } },
            { "aright", new[] {
                "................", "................", "....kkkkkkkkkkkk", "................", "........kkkkkkkk",
                "................", "....kkkkkkkkkkkk", "................", "........kkkkkkkk", "................",
                "....kkkkkkkkkkkk", "................", "........kkkkkkkk", "................", "................", "................" } },
            { "bullets", new[] {
                "................", "................", ".kk..kkkkkkkkk..", ".kk.............", "................",
                "................", ".kk..kkkkkkkkk..", ".kk.............", "................", "................",
                ".kk..kkkkkkkkk..", ".kk.............", "................", "................", "................", "................" } },
            { "color", new[] {
                "................", "................", "......kk........", ".....kwwk.......", "....kwwwwk......",
                "...kwwwwwwk.....", "..kwwwwwwwwk....", ".kkwwwwwwwwkk...", "..kkwwwwwwkk.r..", "...kkwwwwkk..rr.",
                "....kkwwkk...rr.", ".....kkkk.....r.", "................", "rrrrrrrrrrrrrrrr", "rrrrrrrrrrrrrrrr", "................" } },
            { "date", new[] {
                "................", ".kkkkkkkkkkkkk..", ".krrrrrrrrrrrk..", ".kkkkkkkkkkkkk..", ".kwwwwwwwwwwwk..",
                ".kwkwkwkwkwkwk..", ".kwwwwwwwwwwwk..", ".kwkwkwkwkwkwk..", ".kwwwwwwwwwwwk..", ".kwkwkwkwkwkwk..",
                ".kwwwwwwwwwwwk..", ".kwkwkwkwwwwwk..", ".kwwwwwwwwwwwk..", ".kkkkkkkkkkkkk..", "................", "................" } },
            { "key", new[] { "................", "................", "..kkkk..........", ".kyyyyk.........", "kyykkyyk........", "kyk..kyk........", "kyk..kyk........", "kyykkyykkkkkkkk.", ".kyyyyyyyyyyyyyk", "..kkkkkkkYyyYyyk", "........kYkkYkk.", "........kk..k...", "................", "................", "................", "................" } },
            { "update", new[] { "................", ".....kkkkkk.....", "...kkBbbbbBkk...", "..kBbbGGbbbbBk..", "..kbbGGGGbbbbk..", ".kbbbGGGbbbGbbk.", ".kbbbbGbbbGGGbk.", ".kbbbbbbbbbGGbk.", ".kbbbbbbbbbbbbk.", ".kbbGGbbbbbbbbk.", "..kbGGGbbbbbk...", "..kBbGbbbbk.Gk..", "...kkBbbbk.GGGk.", ".....kkkkkGGGGGk", "..........kkkkk.", "................" } },
            { "users", new[] { "................", "....kkk.........", "...kyyyk........", "...kyyyk..kkk...", "...kyyyk.kyyyk..", "....kyk..kyyyk..", "..kkkkkkkkyyyk..", ".kBBBBBkkkkyk...", ".kBbbbBkGGGGGk..", ".kBbbbBkGllllGk.", ".kBbbbBkGllllGk.", ".kBbbbBkGllllGk.", ".kkkkkkkGllllGk.", "........kkkkkk..", "................", "................" } },
            { "joystick", new[] { "................", "......kkk.......", ".....krrrk......", ".....krrrk......", "......krk.......", "......kdk.......", "......kdk.......", "......kdk.......", "..kkkkkdkkkkk...", ".kwwwwwwwwwwgk..", ".kwgggggggrgdk..", ".kwggggggggggdk.", ".kddddddddddddk.", "..kkkkkkkkkkkk..", "................", "................" } },
            { "devices", new[] { "................", ".....kkkkkk.....", "....kbbbbbbk....", "...kbbbwbbbbk...", "...kbbbwwbbbk...", "...kbwbwbwbbk...", "...kbbwwwbbbk...", "...kbbbwbbbbk...", "...kbbwwwbbbk...", "...kbwbwbwbbk...", "...kbbbwwbbbk...", "...kbbbwbbbbk...", "....kbbbbbbk....", ".....kkkkkk.....", "................", "................" } },
            { "globe", new[] { "................", ".....kkkkkk.....", "...kkbbwbGGkk...", "..kbbwbGGGGbbk..", "..kbwbGGGGbbbk..", ".kbbbbGGGbbGGbk.", ".kbbbbbGbbGGGbk.", ".kGbbbbbbbbGGbk.", ".kGGbbbbbbbbbbk.", ".kGGGbbbbbbbbbk.", "..kGGGbbbGGbbk..", "..kbGGbbGGGGbk..", "...kkbbbbGGkk...", ".....kkkkkk.....", "................", "................" } },
            { "back", new[] { "................", "................", "......k.........", ".....kk.........", "....kGk.........", "...kGlkkkkkkkk..", "..kGllllllllllk.", ".kGlllllllllllk.", "..kGGGGGGGGGGGk.", "...kGGkkkkkkkk..", "....kGk.........", ".....kk.........", "......k.........", "................", "................", "................" } },
            { "stop", new[] { "................", ".....kkkkkk.....", "....krrrrrrk....", "...krrrrrrrrk...", "..krrwrrrrwrRk..", "..krwwwrrwwwRk..", "..krrwwwwwwrRk..", "..krrrwwwwrrRk..", "..krrrwwwwrrRk..", "..krrwwwwwwrRk..", "..krwwwrrwwwRk..", "...krwrrrrwRk...", "....kRRRRRRk....", ".....kkkkkk.....", "................", "................" } },
            { "refresh", new[] { "................", "..kkkkkkkk......", "..kwwwwwwkk.....", "..kwwwwwwkwk....", "..kwwwGGGGkkk...", "..kwwGlkkkGwk...", "..kwGlkwwGGGk...", "..kwGkwwwwGwk...", "..kwGwwwwkGwk...", "..kwGGGwwkGwk...", "..kwwGkkkGlwk...", "..kwwwGGGGwwk...", "..kwwwwwwwwwk...", "..kkkkkkkkkkk...", "................", "................" } },
            { "home", new[] { "................", ".......kk..kk...", "......kRRk.kk...", ".....kRRRRkkk...", "....kRRRRRRkk...", "...kRRRRRRRRk...", "..kRRRRRRRRRRk..", ".kkkkkkkkkkkkkk.", "..kyyyyyyyyyyk..", "..kykkkyykkkyk..", "..kykCkyykRkyk..", "..kykkkyykRkyk..", "..kyyyyyykRkyk..", "..kyyyyyykRkyk..", "..kkkkkkkkkkkk..", "................" } },
            { "favorites", new[] { "................", "................", "..YYYYY.........", ".YyyyyyY........", "YwwwwwwwYYYYYYY.", "Ywyyyyyykyyyyyyk", "Ywyyyyykrkyyyyyk", "Ywyykkkkrkkkkyyk", "Ywyykrrrrrrrkyyk", "Ywyyykrrrrrkyyyk", "Ywyyyykrrrkyyyyk", "Ywyyykrrkrrkyyyk", "YYYYYkkYYYkkYYYk", ".kkkkkkkkkkkkkkk", "................", "................" } },
            { "history", new[] { "................", ".....kkkkkk.....", "...kkwwwwwwkk...", "..kwwwwkwwwwwk..", "..kwwwwkwwwwwk..", ".kwwwwwkwwwwwwk.", ".kwwwwwkwwwwwwk.", ".kkwwwwkkkkwwkk.", ".kwwwwwwwwwwwwk.", ".kwwwwwwwwwwwwk.", "..kwwwwwwwwwwk..", "..kwwwwwkwwwwk..", "...kkwwwwwwkk...", ".....kkkkkk.....", "................", "................" } },
            { "forward", new[] { "................", "................", ".........k......", ".........kk.....", ".........kGk....", "..kkkkkkkklGk...", ".kllllllllllGk..", ".klllllllllllGk.", ".kGGGGGGGGGGGk..", "..kkkkkkkkGGk...", ".........kGk....", ".........kk.....", ".........k......", "................", "................", "................" } },
        };

        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();

        /// <summary>The 16 x 16 picture at 1 pixel per cell (used to build all sizes).</summary>
        static Bitmap Raw(string name)
        {
            string[] m;
            if (!maps.TryGetValue(name, out m)) m = maps["blank"];
            var bmp = new Bitmap(16, 16, PixelFormat.Format32bppArgb);
            for (int y = 0; y < 16 && y < m.Length; y++)
                for (int x = 0; x < 16 && x < m[y].Length; x++)
                {
                    Color c;
                    if (pal.TryGetValue(m[y][x], out c)) bmp.SetPixel(x, y, c);
                }
            return bmp;
        }

        public static bool Has(string name) { return maps.ContainsKey(name); }

        /// <summary>An icon picture: 16 x 16 (small) or 32 x 32 (large), times the screen scale.</summary>
        public static Bitmap Get(string name, bool large)
        {
            return Get(name, (large ? 32 : 16) * Look.S);
        }
        public static Bitmap Get(string name, int size)
        {
            string key = name + "@" + size;
            Bitmap b;
            if (cache.TryGetValue(key, out b)) return b;
            b = Classic.Get(name, size);
            if (b != null) { cache[key] = b; return b; }
            using (var raw = Raw(name))
            {
                b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(b))
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(raw, new Rectangle(0, 0, size, size));
                }
            }
            cache[key] = b;
            return b;
        }

        /// <summary>16-color icons with hard edges, like 1995 (Taskbar Properties > "1995 icons for other apps").</summary>
        public static bool EraOn { get { return Prefs.Get("RetroIcons", true); } }

        static readonly Color[] vga = {
            Color.FromArgb(0, 0, 0), Color.FromArgb(128, 0, 0), Color.FromArgb(0, 128, 0), Color.FromArgb(128, 128, 0),
            Color.FromArgb(0, 0, 128), Color.FromArgb(128, 0, 128), Color.FromArgb(0, 128, 128), Color.FromArgb(192, 192, 192),
            Color.FromArgb(128, 128, 128), Color.FromArgb(255, 0, 0), Color.FromArgb(0, 255, 0), Color.FromArgb(255, 255, 0),
            Color.FromArgb(0, 0, 255), Color.FromArgb(255, 0, 255), Color.FromArgb(0, 255, 255), Color.FromArgb(255, 255, 255) };
        /// <summary>The 1995 256-color palette: the 20 Windows system colors and the 6x6x6 color cube. Modern icons
        /// keep their colors in it (16 colors alone turn an orange logo into grey speckles).</summary>
        static readonly Color[] palette = MakePalette();
        static Color[] MakePalette()
        {
            var list = new List<Color>(vga);
            list.AddRange(new[] { Color.FromArgb(192, 220, 192), Color.FromArgb(166, 202, 240), Color.FromArgb(255, 251, 240), Color.FromArgb(160, 160, 164) });
            for (int r = 0; r < 6; r++) for (int g = 0; g < 6; g++) for (int b = 0; b < 6; b++) list.Add(Color.FromArgb(r * 51, g * 51, b * 51));
            return list.ToArray();
        }
        public static bool InPalette(Color c) { foreach (var p in palette) if (p.R == c.R && p.G == c.G && p.B == c.B) return true; return false; }

        /// <summary>Any app's icon made to fit in 1995: shrunk to 16 or 32 pixels, cut to the 1995 256-color palette
        /// (flat colors, no dots) with hard (on/off) transparency, then blown up with big square pixels for the screen scale.
        /// With the setting off it's only resized smoothly.</summary>
        public static Bitmap Era(Image src, int logical)
        {
            if (src == null) return null;
            int size = logical * Look.S;
            if (!EraOn) return Scale(src, size, false);
            using (var small = Scale(src, logical, false))
            {
                var rect = new Rectangle(0, 0, logical, logical);
                var data = small.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
                var px = new int[logical * logical];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0, px, 0, px.Length);
                // 1. hard transparency, and soft edges un-blended so they don't go dark
                var opaque = new List<int>();
                for (int i = 0; i < px.Length; i++)
                {
                    int c = px[i], a = (c >> 24) & 255;
                    if (a < 128) { px[i] = 0; continue; }
                    int r = (c >> 16) & 255, g = (c >> 8) & 255, b = c & 255;
                    if (a < 255) { r = Math.Min(255, r * 255 / a); g = Math.Min(255, g * 255 / a); b = Math.Min(255, b * 255 / a); }
                    px[i] = (255 << 24) | (r << 16) | (g << 8) | b;
                    opaque.Add(i);
                }
                // 2. a few main colors for this icon, like a hand-drawn 1995 icon (5 at 16 pixels, 7 at 32),
                //    each snapped to the 1995 palette; every pixel takes its nearest main color
                var main = MainColors(px, opaque, logical <= 16 ? 5 : 7);
                foreach (int i in opaque)
                {
                    int c = px[i];
                    px[i] = NearestOf(main, (c >> 16) & 255, (c >> 8) & 255, c & 255).ToArgb();
                }
                System.Runtime.InteropServices.Marshal.Copy(px, 0, data.Scan0, px.Length);
                small.UnlockBits(data);
                return Scale(small, size, true);
            }
        }
        static Color Nearest(int r, int g, int b) { return NearestOf(palette, r, g, b); }

        /// <summary>The closest color as the eye sees it (CIE94 color difference in Lab, which keeps the hue:
        /// a pale orange stays orange instead of turning khaki).</summary>
        static Color NearestOf(IList<Color> list, int r, int g, int b)
        {
            double L, A, B; Lab(r, g, b, out L, out A, out B);
            double C1 = Math.Sqrt(A * A + B * B);
            Color best = list[0]; double bd = double.MaxValue;
            foreach (var c in list)
            {
                double l2, a2, b2; LabOf(c, out l2, out a2, out b2);
                double dL = L - l2, C2 = Math.Sqrt(a2 * a2 + b2 * b2), dC = C1 - C2;
                double da = A - a2, db = B - b2;
                double dH2 = Math.Max(0, da * da + db * db - dC * dC);
                double sc = 1 + 0.045 * C1, sh = 1 + 0.015 * C1;
                double d = dL * dL + (dC / sc) * (dC / sc) + dH2 / (sh * sh);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }
        static readonly Dictionary<int, double[]> labCache = new Dictionary<int, double[]>();
        static void LabOf(Color c, out double L, out double A, out double B)
        {
            double[] v;
            lock (labCache)
                if (!labCache.TryGetValue(c.ToArgb(), out v)) { v = new double[3]; Lab(c.R, c.G, c.B, out v[0], out v[1], out v[2]); labCache[c.ToArgb()] = v; }
            L = v[0]; A = v[1]; B = v[2];
        }
        static void Lab(int r, int g, int b, out double L, out double A, out double B)
        {
            Func<int, double> lin = v => { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); };
            double R = lin(r), G = lin(g), Bl = lin(b);
            double X = (R * 0.4124 + G * 0.3576 + Bl * 0.1805) / 0.95047, Y = R * 0.2126 + G * 0.7152 + Bl * 0.0722, Z = (R * 0.0193 + G * 0.1192 + Bl * 0.9505) / 1.08883;
            Func<double, double> f = t => t > 0.008856 ? Math.Pow(t, 1 / 3.0) : 7.787 * t + 16 / 116.0;
            double fx = f(X), fy = f(Y), fz = f(Z);
            L = 116 * fy - 16; A = 500 * (fx - fy); B = 200 * (fy - fz);
        }

        /// <summary>Up to k main colors of the opaque pixels (a few rounds of k-means, started from colors far
        /// apart), each made a 1995 palette color.</summary>
        static List<Color> MainColors(int[] px, List<int> opaque, int k)
        {
            var result = new List<Color>();
            if (opaque.Count == 0) { result.Add(Color.Black); return result; }
            var pts = new int[opaque.Count, 3];
            for (int i = 0; i < opaque.Count; i++) { int c = px[opaque[i]]; pts[i, 0] = (c >> 16) & 255; pts[i, 1] = (c >> 8) & 255; pts[i, 2] = c & 255; }
            int n = opaque.Count;
            Func<double, double, double, int, double> dist = (r, g, b, i) => { double dr = r - pts[i, 0], dg = g - pts[i, 1], db = b - pts[i, 2]; return dr * dr * 2 + dg * dg * 4 + db * db * 3; };
            var centers = new List<double[]>();
            centers.Add(new double[] { pts[0, 0], pts[0, 1], pts[0, 2] });
            var best = new double[n];
            for (int i = 0; i < n; i++) best[i] = dist(centers[0][0], centers[0][1], centers[0][2], i);
            while (centers.Count < k)
            {
                int far = 0;
                for (int i = 1; i < n; i++) if (best[i] > best[far]) far = i;
                if (best[far] < 1500) break;                      // the rest are close to a color we have
                var c = new double[] { pts[far, 0], pts[far, 1], pts[far, 2] };
                centers.Add(c);
                for (int i = 0; i < n; i++) best[i] = Math.Min(best[i], dist(c[0], c[1], c[2], i));
            }
            var owner = new int[n];
            for (int round = 0; round < 6; round++)
            {
                for (int i = 0; i < n; i++)
                {
                    int bi = 0; double bd = double.MaxValue;
                    for (int j = 0; j < centers.Count; j++) { double d = dist(centers[j][0], centers[j][1], centers[j][2], i); if (d < bd) { bd = d; bi = j; } }
                    owner[i] = bi;
                }
                var sum = new double[centers.Count, 4];
                for (int i = 0; i < n; i++) { sum[owner[i], 0] += pts[i, 0]; sum[owner[i], 1] += pts[i, 1]; sum[owner[i], 2] += pts[i, 2]; sum[owner[i], 3]++; }
                for (int j = 0; j < centers.Count; j++)
                    if (sum[j, 3] > 0) centers[j] = new[] { sum[j, 0] / sum[j, 3], sum[j, 1] / sum[j, 3], sum[j, 2] / sum[j, 3] };
            }
            foreach (var c in centers)
            {
                var p = Nearest((int)Math.Round(c[0]), (int)Math.Round(c[1]), (int)Math.Round(c[2]));
                if (!result.Contains(p)) result.Add(p);
            }
            return result;
        }
        static Bitmap Scale(Image img, int size, bool blocky)
        {
            var b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = blocky || img.Width == size ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(img, new Rectangle(0, 0, size, size));
            }
            return b;
        }
        /// <summary>The same for a Windows icon (the icon is disposed).</summary>
        public static Bitmap Era(Icon ic, int logical)
        {
            if (ic == null) return null;
            try { using (ic) using (var b = ic.ToBitmap()) return Era(b, logical); }
            catch { return null; }
        }

        /// <summary>Forgets loaded pictures (after the icon folder changes).</summary>
        public static void Reset() { cache.Clear(); icons.Clear(); Classic.Reset(); }

        static readonly Dictionary<string, Icon> icons = new Dictionary<string, Icon>();
        /// <summary>A Windows icon (for window title bars and the taskbar).</summary>
        public static Icon AsIcon(string name)
        {
            Icon ic;
            if (icons.TryGetValue(name, out ic)) return ic;
            try { ic = Icon.FromHandle(Get(name, 32).GetHicon()); } catch { ic = null; }
            icons[name] = ic;
            return ic;
        }

        /// <summary>Draws an icon in its "selected" look: a navy checkerboard over it, like 1995.</summary>
        public static void DrawSelected(Graphics g, Image img, Rectangle r)
        {
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(img, r);
            var bmp = img as Bitmap;
            if (bmp == null) return;
            // dither only over the icon's own pixels
            using (var mask = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb))
            {
                using (var mg = Graphics.FromImage(mask))
                {
                    mg.InterpolationMode = InterpolationMode.NearestNeighbor;
                    mg.PixelOffsetMode = PixelOffsetMode.Half;
                    mg.DrawImage(img, new Rectangle(0, 0, r.Width, r.Height));
                }
                int s = Look.S;
                for (int y = 0; y < r.Height; y++)
                    for (int x = 0; x < r.Width; x++)
                    {
                        bool on = ((x / s) + (y / s)) % 2 == 0;
                        mask.SetPixel(x, y, on && mask.GetPixel(x, y).A > 0 ? Look.Navy : Color.Transparent);
                    }
                g.DrawImage(mask, r);
            }
        }

        /// <summary>The shortcut arrow in the corner of an icon.</summary>
        public static void DrawShortcut(Graphics g, Rectangle r, bool large)
        {
            // a shortcut arrow from the user's own Windows 95 files is drawn for a 32-pixel icon; the built-in ones are 1:1 pixel art
            Bitmap b = Classic.Get("shortcut", 16 * (large ? 2 : 1) * Look.S);
            if (b == null) b = Get(large ? "shortcut" : "shortcut_s", 16 * Look.S);
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(b, new Rectangle(r.X, r.Bottom - b.Height, b.Width, b.Height));
        }
    }

    /// <summary>The original 1995 icons, read from the user's own Windows 95 files.
    /// Retro95 doesn't ship Microsoft's artwork. Put files from a Windows 95 installation (SHELL32.DLL, NOTEPAD.EXE,
    /// DESK.CPL... or a whole WINDOWS folder) or single pictures named like Retro95's icons (folder.ico, logo.png...)
    /// in %APPDATA%\Retro95\Icons, and they replace the built-in pixel art.</summary>
    internal static class Classic
    {
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int ExtractIconExW(string file, int index, IntPtr[] large, IntPtr[] small, int count);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        public static string DefaultFolder { get { return Path.Combine(Prefs.Folder, "Icons"); } }
        public static string Folder
        {
            get { string d = Prefs.Get("IconFolder", ""); return d.Length > 0 ? d : DefaultFolder; }
        }

        /// <summary>Where each picture is in Windows 95's own files (file,index; | separates alternatives).
        /// The SHELL32.DLL numbers are the ones Windows has kept since 1995.</summary>
        static readonly Dictionary<string, string> sources = new Dictionary<string, string>
        {
            { "blank", "shell32.dll,0" }, { "document", "shell32.dll,1" }, { "app", "shell32.dll,2" },
            { "folder", "shell32.dll,3" }, { "folderopen", "shell32.dll,4" }, { "floppy", "shell32.dll,6" },
            { "drive", "shell32.dll,8" }, { "netdrive", "shell32.dll,9" }, { "cdrom", "shell32.dll,11" },
            { "computer", "shell32.dll,15" }, { "printer", "shell32.dll,16" }, { "network", "shell32.dll,17" },
            { "programs", "shell32.dll,19" }, { "documents", "shell32.dll,20" }, { "settings", "shell32.dll,21" },
            { "find", "shell32.dll,22" }, { "help", "shell32.dll,23" }, { "run", "shell32.dll,24" },
            { "shutdown", "shell32.dll,27" }, { "shortcut", "shell32.dll,29" }, { "recycle", "shell32.dll,31" },
            { "recyclefull", "shell32.dll,32" }, { "control", "shell32.dll,35" }, { "printers", "shell32.dll,37" },
            { "fonts", "shell32.dll,38" }, { "taskbar", "shell32.dll,39" },
            { "notepad", "notepad.exe,0" }, { "write", "wordpad.exe,0|write.exe,0" }, { "paint", "mspaint.exe,0|pbrush.exe,0" },
            { "calc", "calc.exe,0" }, { "mines", "winmine.exe,0" }, { "explorer", "explorer.exe,0" },
            { "display", "desk.cpl,0" }, { "clock", "timedate.cpl,0" }, { "date", "timedate.cpl,0" },
            { "sound", "mmsys.cpl,0" }, { "system", "sysdm.cpl,0" }, { "regional", "intl.cpl,0" },
            { "access", "access.cpl,0" }, { "mouse", "main.cpl,0" }, { "keyboard", "main.cpl,1" }, { "power", "power.cpl,0" },
        };

        static List<string> dirs;
        static readonly Dictionary<string, Bitmap> found = new Dictionary<string, Bitmap>();

        public static void Reset()
        {
            dirs = null;
            foreach (var b in found.Values) if (b != null) b.Dispose();
            found.Clear();
        }

        static List<string> Dirs()
        {
            if (dirs != null) return dirs;
            dirs = new List<string>();
            string root = Folder;
            if (!Native.IsWindows || !Directory.Exists(root)) return dirs;
            // the folder itself, and a copied WINDOWS or WINDOWS\SYSTEM folder inside it
            foreach (var d in new[] { root, Path.Combine(root, "SYSTEM"), Path.Combine(root, "WINDOWS"), Path.Combine(root, "WINDOWS", "SYSTEM") })
                if (Directory.Exists(d)) dirs.Add(d);
            return dirs;
        }

        static string Find(string file)
        {
            foreach (var d in Dirs())
            {
                string p = Path.Combine(d, file);
                if (File.Exists(p)) return p;
            }
            return null;
        }

        /// <summary>The 1995 picture at the given size, or null to use Retro95's own.</summary>
        public static Bitmap Get(string name, int size)
        {
            if (Dirs().Count == 0) return null;
            bool large = size >= 24 * Look.S;
            Bitmap pic = Load(name, large);
            if (pic == null) return null;
            var b = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(b))
            {
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(pic, new Rectangle(0, 0, size, size));
            }
            return b;
        }

        static Bitmap Load(string name, bool large)
        {
            string key = name + (large ? "@L" : "@S");
            Bitmap b;
            if (found.TryGetValue(key, out b)) return b;
            b = null;
            try
            {
                // 1. a picture of its own: name.ico / name.png / name.bmp / name.gif
                foreach (var ext in new[] { ".ico", ".png", ".bmp", ".gif" })
                {
                    string p = Find(name + ext);
                    if (p == null) continue;
                    if (ext == ".ico")
                        using (var ic = new Icon(p, large ? 32 : 16, large ? 32 : 16)) b = ic.ToBitmap();
                    else
                        using (var img = Image.FromFile(p)) b = new Bitmap(img);
                    if (ext == ".bmp") b.MakeTransparent(Color.FromArgb(255, 0, 255)); // magenta = see-through
                    break;
                }
                // 2. the icon inside a Windows 95 file
                string src;
                if (b == null && sources.TryGetValue(name, out src))
                    foreach (var alt in src.Split('|'))
                    {
                        string[] parts = alt.Split(',');
                        string p = Find(parts[0]);
                        if (p == null) continue;
                        b = Extract(p, int.Parse(parts[1]), large);
                        if (b != null) break;
                    }
            }
            catch (Exception ex) { Program.Log(ex); b = null; }
            found[key] = b;
            return b;
        }

        static Bitmap Extract(string file, int index, bool large)
        {
            var l = new IntPtr[1]; var sm = new IntPtr[1];
            if (ExtractIconExW(file, index, l, sm, 1) <= 0) return null;
            try
            {
                IntPtr h = large ? l[0] : (sm[0] != IntPtr.Zero ? sm[0] : l[0]);
                if (h == IntPtr.Zero) return null;
                using (var ic = Icon.FromHandle(h)) return ic.ToBitmap();
            }
            finally
            {
                if (l[0] != IntPtr.Zero) DestroyIcon(l[0]);
                if (sm[0] != IntPtr.Zero) DestroyIcon(sm[0]);
            }
        }

        /// <summary>Which icon of an icon pack (like the "win95-winxp_icons" collection) stands for each Retro95 icon.
        /// Only the names are written here: the pictures come from the pack you have.</summary>
        static readonly string[,] packNames =
        {
            { "blank", "w95_1" }, { "document", "w95_2" }, { "app", "w95_3" }, { "folder", "w95_4" }, { "folderopen", "w95_5" },
            { "floppy", "w95_7" }, { "drive", "w95_9" }, { "netdrive", "w95_10" }, { "cdrom", "w95_12" }, { "computer", "w95_16" },
            { "printer", "w95_17" }, { "network", "w95_18" }, { "programs", "w95_20" }, { "documents", "w95_21" }, { "settings", "w95_22" },
            { "find", "w95_23" }, { "help", "w95_24" }, { "run", "w95_25" }, { "shutdown", "w95_28" }, { "recycle", "w95_32" },
            { "recyclefull", "w95_33" }, { "control", "w95_36" }, { "printers", "w95_38" }, { "fonts", "w95_39" }, { "logo", "w95_40" },
            { "notepad", "w98_notepad" }, { "write", "w98_write_wordpad" }, { "paint", "w98_paint_old" }, { "calc", "w98_calculator" },
            { "mines", "w98_minesweeper" }, { "dos", "w98_ms-dos" }, { "explorer", "w98_computer_explorer" }, { "display", "w98_display_properties" },
            { "clock", "w98_time_and_date" }, { "date", "w98_time_and_date" }, { "sound", "w98_loudspeaker_rays" }, { "system", "w98_computer_gear" },
            { "regional", "w98_globe_map" }, { "access", "w98_accessibility" }, { "mouse", "w98_mouse" }, { "keyboard", "w98_keyboard" },
            { "power", "w98_power_management" }, { "image", "w98_paint_file" }, { "info", "w98_msg_information" }, { "warning", "w98_msg_warning" },
            { "question", "w98_msg_question" }, { "error", "w98_msg_error" }, { "key", "w98_key_padlock" }, { "update", "w98_windows_update_large" },
            { "users", "w98_users" }, { "joystick", "w98_joystick" }, { "devices", "w98_hardware" }, { "taskbar", "w98_start_menu_shortcuts" },
        };

        /// <summary>A downloaded icon pack (a .zip, or the folder it was unpacked to) in your Downloads folder, if there is one.</summary>
        public static string FindPack()
        {
            try
            {
                string dl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                if (!Directory.Exists(dl)) return null;
                foreach (var f in Directory.GetFiles(dl, "*.zip"))
                    if (Path.GetFileName(f).IndexOf("icons", StringComparison.OrdinalIgnoreCase) >= 0 && PackHas(f)) return f;
                foreach (var d in Directory.GetDirectories(dl))
                    if (Path.GetFileName(d).IndexOf("icons", StringComparison.OrdinalIgnoreCase) >= 0 && PackHas(d)) return d;
            }
            catch { }
            return null;
        }

        static bool PackHas(string zipOrFolder)
        {
            try { return Entries(zipOrFolder, null).ContainsKey("w95_4.ico"); } catch { return false; }
        }

        /// <summary>The .ico files in a zip or a folder (and its subfolders), by file name; copies them to dest if given.</summary>
        static Dictionary<string, string> Entries(string zipOrFolder, Dictionary<string, string> copy)
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(zipOrFolder))
            {
                foreach (var f in Directory.GetFiles(zipOrFolder, "*.ico", SearchOption.AllDirectories))
                {
                    string n = Path.GetFileName(f);
                    if (!r.ContainsKey(n)) r[n] = f;
                    string to;
                    if (copy != null && copy.TryGetValue(n, out to)) File.Copy(f, to, true);
                }
                return r;
            }
            using (var zip = System.IO.Compression.ZipFile.OpenRead(zipOrFolder))
                foreach (var e in zip.Entries)
                {
                    if (!e.Name.EndsWith(".ico", StringComparison.OrdinalIgnoreCase) || e.Length > 1024 * 1024) continue;
                    if (!r.ContainsKey(e.Name)) r[e.Name] = e.FullName;
                    string to;
                    if (copy != null && copy.TryGetValue(e.Name, out to))
                        using (var src = e.Open())
                        using (var dst = File.Create(to)) src.CopyTo(dst);
                }
            return r;
        }

        /// <summary>Copies the pack's icons, renamed to Retro95's names, into the icon folder. Returns how many.</summary>
        public static int ImportPack(string zipOrFolder)
        {
            Directory.CreateDirectory(DefaultFolder);
            var have = Entries(zipOrFolder, null);
            var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var targets = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < packNames.GetLength(0); i++)
            {
                string file = packNames[i, 1] + ".ico";
                if (!have.ContainsKey(file)) continue;
                targets.Add(new KeyValuePair<string, string>(file, Path.Combine(DefaultFolder, packNames[i, 0] + ".ico")));
            }
            // one pack file can stand for two icons (clock and date): copy it once, then duplicate
            foreach (var t in targets) if (!copy.ContainsKey(t.Key)) copy[t.Key] = t.Value;
            Entries(zipOrFolder, copy);
            foreach (var t in targets)
            {
                string first = copy[t.Key];
                if (!string.Equals(first, t.Value, StringComparison.OrdinalIgnoreCase) && File.Exists(first)) File.Copy(first, t.Value, true);
            }
            Prefs.Set("IconFolder", "");
            Icons.Reset();
            return targets.Count;
        }

        /// <summary>A picture to use as the Start menu banner (banner.png / banner.bmp in the icon folder).</summary>
        public static Image Banner
        {
            get
            {
                if (bannerTried) return banner;
                bannerTried = true;
                try
                {
                    foreach (var n in new[] { "banner.png", "banner.bmp", "banner.gif" })
                    {
                        string p = Find(n);
                        if (p != null) { using (var img = Image.FromFile(p)) banner = new Bitmap(img); break; }
                    }
                }
                catch (Exception ex) { Program.Log(ex); }
                return banner;
            }
        }
        static Image banner; static bool bannerTried;

        /// <summary>How many 1995 files and pictures were found (for Taskbar Properties).</summary>
        public static string Summary()
        {
            Reset(); bannerTried = false; banner = null;
            if (Dirs().Count == 0) return "The folder is empty or missing, so Retro95 uses its own icons.";
            int pics = 0;
            var names = new List<string>(sources.Keys) { "logo" };
            foreach (var n in names) if (Load(n, true) != null) pics++;
            return string.Format("Found {0} of {1} classic icons{2}.", pics, names.Count,
                Banner != null ? " and a Start menu banner" : "");
        }
    }
}
