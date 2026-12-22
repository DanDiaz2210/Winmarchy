using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace Winmarchy.Models
{
    public class ThemePalette
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public bool IsLight { get; set; }
        public string DarkCounterpartId { get; set; }
        public string Background { get; set; }
        public string Surface { get; set; }
        public string SurfaceHover { get; set; }
        public string Border { get; set; }
        public string Foreground { get; set; }
        public string Muted { get; set; }
        public string Accent { get; set; }
        public string Green { get; set; }
        public string Yellow { get; set; }
        public string Red { get; set; }
        public string Purple { get; set; }
        public string Cyan { get; set; }

        public SolidColorBrush BackgroundBrush { get { return ParseBrush(Background); } }
        public SolidColorBrush SurfaceBrush { get { return ParseBrush(Surface); } }
        public SolidColorBrush SurfaceHoverBrush { get { return ParseBrush(SurfaceHover); } }
        public SolidColorBrush BorderBrush { get { return ParseBrush(Border); } }
        public SolidColorBrush ForegroundBrush { get { return ParseBrush(Foreground); } }
        public SolidColorBrush MutedBrush { get { return ParseBrush(Muted); } }
        public SolidColorBrush AccentBrush { get { return ParseBrush(Accent); } }
        public SolidColorBrush GreenBrush { get { return ParseBrush(Green); } }
        public SolidColorBrush YellowBrush { get { return ParseBrush(Yellow); } }
        public SolidColorBrush RedBrush { get { return ParseBrush(Red); } }
        public SolidColorBrush PurpleBrush { get { return ParseBrush(Purple); } }
        public SolidColorBrush CyanBrush { get { return ParseBrush(Cyan); } }

        private static SolidColorBrush ParseBrush(string hex)
        {
            var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();
            return brush;
        }

        public static readonly List<ThemePalette> Presets = new List<ThemePalette>
        {
            new ThemePalette
            {
                Id = "one-dark-pro",
                Name = "One Dark Pro",
                Background = "#282c34",
                Surface = "#21252b",
                SurfaceHover = "#353b45",
                Border = "#181a1f",
                Foreground = "#abb2bf",
                Muted = "#5c6370",
                Accent = "#61afef",
                Green = "#98c379",
                Yellow = "#e5c07b",
                Red = "#e06c75",
                Purple = "#c678dd",
                Cyan = "#56b6c2"
            },
            new ThemePalette
            {
                Id = "tokyo-night",
                Name = "Tokyo Night",
                Background = "#1a1b26",
                Surface = "#16161e",
                SurfaceHover = "#292e42",
                Border = "#101014",
                Foreground = "#c0caf5",
                Muted = "#565f89",
                Accent = "#7aa2f7",
                Green = "#9ece6a",
                Yellow = "#e0af68",
                Red = "#f7768e",
                Purple = "#bb9af7",
                Cyan = "#7dcfff"
            },
            new ThemePalette
            {
                Id = "matte-black",
                Name = "Matte Black",
                Background = "#121212",
                Surface = "#1a1a1a",
                SurfaceHover = "#262626",
                Border = "#0a0a0a",
                Foreground = "#bebebe",
                Muted = "#666666",
                Accent = "#e68e0d",
                Green = "#8abeb7",
                Yellow = "#f0c674",
                Red = "#cc6666",
                Purple = "#b294bb",
                Cyan = "#81a2be"
            },
            new ThemePalette
            {
                Id = "catppuccin-mocha",
                Name = "Catppuccin Mocha",
                Background = "#1e1e2e",
                Surface = "#181825",
                SurfaceHover = "#313244",
                Border = "#11111b",
                Foreground = "#cdd6f4",
                Muted = "#6c7086",
                Accent = "#89b4fa",
                Green = "#a6e3a1",
                Yellow = "#f9e2af",
                Red = "#f38ba8",
                Purple = "#cba6f7",
                Cyan = "#94e2d5"
            },
            new ThemePalette
            {
                Id = "gruvbox-dark",
                Name = "Gruvbox Dark",
                Background = "#282828",
                Surface = "#1d2021",
                SurfaceHover = "#3c3836",
                Border = "#141617",
                Foreground = "#ebdbb2",
                Muted = "#928374",
                Accent = "#83a598",
                Green = "#b8bb26",
                Yellow = "#fabd2f",
                Red = "#fb4934",
                Purple = "#d3869b",
                Cyan = "#8ec07c"
            },
            new ThemePalette
            {
                Id = "nord",
                Name = "Nord",
                Background = "#2e3440",
                Surface = "#272c36",
                SurfaceHover = "#3b4252",
                Border = "#222630",
                Foreground = "#d8dee9",
                Muted = "#616e88",
                Accent = "#88c0d0",
                Green = "#a3be8c",
                Yellow = "#ebcb8b",
                Red = "#bf616a",
                Purple = "#b48ead",
                Cyan = "#8fbcbb"
            },
            new ThemePalette
            {
                Id = "kanagawa",
                Name = "Kanagawa",
                Background = "#1f1f28",
                Surface = "#16161d",
                SurfaceHover = "#2a2a37",
                Border = "#121218",
                Foreground = "#dcd7ba",
                Muted = "#727169",
                Accent = "#7e9cd8",
                Green = "#98bb6c",
                Yellow = "#e6c384",
                Red = "#c34043",
                Purple = "#957fb8",
                Cyan = "#7aa89f"
            },
            new ThemePalette
            {
                Id = "everforest",
                Name = "Everforest",
                Background = "#2d353b",
                Surface = "#232a2e",
                SurfaceHover = "#3d484d",
                Border = "#1e2326",
                Foreground = "#d3c6aa",
                Muted = "#859289",
                Accent = "#a7c080",
                Green = "#a7c080",
                Yellow = "#dbbc7f",
                Red = "#e67e80",
                Purple = "#d699b6",
                Cyan = "#83c092"
            },
            new ThemePalette
            {
                Id = "rose-pine",
                Name = "Rosé Pine",
                Background = "#191724",
                Surface = "#1f1d2e",
                SurfaceHover = "#26233a",
                Border = "#12101a",
                Foreground = "#e0def4",
                Muted = "#6e6a86",
                Accent = "#c4a7e7",
                Green = "#9ccfd8",
                Yellow = "#f6c177",
                Red = "#eb6f92",
                Purple = "#c4a7e7",
                Cyan = "#31748f"
            },
            // Gentleman Dark (exact palettes from kattsushi/omarchy-gentleman-theme-*)
            new ThemePalette
            {
                Id = "gentleman-cute",
                Name = "Gentleman Cute",
                IsLight = false,
                Background = "#1a1218",
                Surface = "#140d12",
                SurfaceHover = "#342230",
                Border = "#2a1b26",
                Foreground = "#f6eff3",
                Muted = "#a8889d",
                Accent = "#f095c8",
                Green = "#b4e7c7",
                Yellow = "#f2b86d",
                Red = "#ff718f",
                Purple = "#ffb1dd",
                Cyan = "#a9c7ee"
            },
            new ThemePalette
            {
                Id = "gentleman-sexy",
                Name = "Gentleman Sexy",
                IsLight = false,
                Background = "#1a1218",
                Surface = "#140d12",
                SurfaceHover = "#342230",
                Border = "#2e1624",
                Foreground = "#f6eff3",
                Muted = "#a68295",
                Accent = "#f43888",
                Green = "#b4e7c7",
                Yellow = "#f2b86d",
                Red = "#ff718f",
                Purple = "#c49bff",
                Cyan = "#f095c8"
            },
            // Light Themes
            new ThemePalette
            {
                Id = "gentleman-cute-light",
                Name = "Gentleman Cute Light",
                IsLight = true,
                DarkCounterpartId = "gentleman-cute",
                Background = "#fbf4f8",
                Surface = "#f4e7ef",
                SurfaceHover = "#ead3e1",
                Border = "#dfc0d3",
                Foreground = "#2e1c28",
                Muted = "#7c5d70",
                Accent = "#c94d93",
                Green = "#2b8a5b",
                Yellow = "#b5721c",
                Red = "#d6335c",
                Purple = "#9a4ea8",
                Cyan = "#3b6fa8"
            },
            new ThemePalette
            {
                Id = "gentleman-sexy-light",
                Name = "Gentleman Sexy Light",
                IsLight = true,
                DarkCounterpartId = "gentleman-sexy",
                Background = "#fdf5f8",
                Surface = "#f6e8ee",
                SurfaceHover = "#eed2df",
                Border = "#e3bccc",
                Foreground = "#2a1520",
                Muted = "#7e586b",
                Accent = "#d4196a",
                Green = "#278557",
                Yellow = "#b56e18",
                Red = "#d92b57",
                Purple = "#7c47d6",
                Cyan = "#c24285"
            },
            new ThemePalette
            {
                Id = "catppuccin-latte",
                Name = "Catppuccin Latte",
                IsLight = true,
                DarkCounterpartId = "catppuccin-mocha",
                Background = "#eff1f5",
                Surface = "#e6e9ef",
                SurfaceHover = "#ccd0da",
                Border = "#bcc0cc",
                Foreground = "#4c4f69",
                Muted = "#7c7f93",
                Accent = "#1e66f5",
                Green = "#40a02b",
                Yellow = "#df8e1d",
                Red = "#d20f39",
                Purple = "#8839ef",
                Cyan = "#179299"
            },
            new ThemePalette
            {
                Id = "tokyo-night-day",
                Name = "Tokyo Night Day",
                IsLight = true,
                DarkCounterpartId = "tokyo-night",
                Background = "#e1e2e7",
                Surface = "#d5d6db",
                SurfaceHover = "#c4c8da",
                Border = "#b4b5b9",
                Foreground = "#343b58",
                Muted = "#6172b0",
                Accent = "#2e7de9",
                Green = "#587539",
                Yellow = "#8c6c3e",
                Red = "#f52a65",
                Purple = "#9854f1",
                Cyan = "#007197"
            },
            new ThemePalette
            {
                Id = "everforest-light",
                Name = "Everforest Light",
                IsLight = true,
                DarkCounterpartId = "everforest",
                Background = "#fdf6e3",
                Surface = "#f4f0d9",
                SurfaceHover = "#e6e2cc",
                Border = "#d3c6aa",
                Foreground = "#5c6a72",
                Muted = "#829181",
                Accent = "#8da101",
                Green = "#8da101",
                Yellow = "#dfa000",
                Red = "#f85552",
                Purple = "#df69ba",
                Cyan = "#35a77c"
            },
            new ThemePalette
            {
                Id = "rose-pine-dawn",
                Name = "Rosé Pine Dawn",
                IsLight = true,
                DarkCounterpartId = "rose-pine",
                Background = "#faf4ed",
                Surface = "#fffaf3",
                SurfaceHover = "#f2e9e1",
                Border = "#dfdad9",
                Foreground = "#575279",
                Muted = "#797593",
                Accent = "#907aa9",
                Green = "#286983",
                Yellow = "#ea9d34",
                Red = "#b4637a",
                Purple = "#907aa9",
                Cyan = "#56949f"
            },
            new ThemePalette
            {
                Id = "gruvbox-light",
                Name = "Gruvbox Light",
                IsLight = true,
                DarkCounterpartId = "gruvbox-dark",
                Background = "#fbf1c7",
                Surface = "#f2e5bc",
                SurfaceHover = "#ebdbb2",
                Border = "#d5c4a1",
                Foreground = "#3c3836",
                Muted = "#7c6f64",
                Accent = "#458588",
                Green = "#79740e",
                Yellow = "#b57614",
                Red = "#cc241d",
                Purple = "#b16286",
                Cyan = "#427b58"
            },
            new ThemePalette
            {
                Id = "one-light",
                Name = "One Light",
                IsLight = true,
                DarkCounterpartId = "one-dark-pro",
                Background = "#fafafa",
                Surface = "#f0f0f1",
                SurfaceHover = "#e5e5e6",
                Border = "#d4d4d6",
                Foreground = "#383a42",
                Muted = "#696c77",
                Accent = "#4078f2",
                Green = "#50a14f",
                Yellow = "#c18401",
                Red = "#e45649",
                Purple = "#a626a4",
                Cyan = "#0184bc"
            }
        };

        public ThemePalette ResolveDarkPalette()
        {
            if (!IsLight) return this;
            if (!string.IsNullOrEmpty(DarkCounterpartId))
                return GetById(DarkCounterpartId);
            return Presets[0];
        }

        public static ThemePalette GetById(string id)
        {
            foreach (var t in Presets)
            {
                if (string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase))
                    return t;
            }
            return Presets[0]; // One Dark Pro
        }
    }
}
