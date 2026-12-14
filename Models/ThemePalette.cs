using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace OmarchyBar.Models
{
    public class ThemePalette
    {
        public string Id { get; set; }
        public string Name { get; set; }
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
            }
        };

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
