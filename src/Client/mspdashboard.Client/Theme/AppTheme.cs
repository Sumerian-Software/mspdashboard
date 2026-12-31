using MudBlazor;

namespace mspdashboard.Client.Theme;

/// <summary>
/// Palette taken from the mspdashboard.io marketing site styles.
/// Light and dark values match assets/css/site.css in Sumerian-Software/mspdashboard-site.
/// </summary>
public static class AppTheme {
    public static MudTheme Theme { get; } = new() {
        PaletteLight = new PaletteLight {
            Primary = "#667eea",
            PrimaryDarken = "#4338ca",
            PrimaryLighten = "#a5b4fc",
            PrimaryContrastText = "#ffffff",
            Secondary = "#764ba2",
            SecondaryDarken = "#4c1d95",
            SecondaryLighten = "#c4b5fd",
            SecondaryContrastText = "#ffffff",
            Success = "#059669",
            SuccessContrastText = "#ffffff",
            Info = "#667eea",
            Dark = "#1e293b",
            TextPrimary = "#1e293b",
            TextSecondary = "#64748b",
            TextDisabled = "#94a3b8",
            ActionDefault = "#64748b",
            Background = "#ffffff",
            BackgroundGray = "#f8fafc",
            Surface = "#ffffff",
            DrawerBackground = "#ffffff",
            DrawerText = "#1e293b",
            DrawerIcon = "#64748b",
            AppbarBackground = "#ffffff",
            AppbarText = "#1e293b",
            LinesDefault = "#e2e8f0",
            LinesInputs = "#e2e8f0",
            TableLines = "#e2e8f0",
            Divider = "#e2e8f0",
            DividerLight = "#f1f5f9"
        },
        PaletteDark = new PaletteDark {
            Primary = "#818cf8",
            PrimaryDarken = "#a5b4fc",
            PrimaryLighten = "#c4b5fd",
            PrimaryContrastText = "#0f172a",
            Secondary = "#c4b5fd",
            SecondaryDarken = "#a5b4fc",
            SecondaryLighten = "#ddd6fe",
            SecondaryContrastText = "#0f172a",
            Success = "#34d399",
            SuccessContrastText = "#0f172a",
            Info = "#818cf8",
            Dark = "#0f172a",
            TextPrimary = "#f1f5f9",
            TextSecondary = "#94a3b8",
            TextDisabled = "#64748b",
            ActionDefault = "#94a3b8",
            Background = "#0f172a",
            BackgroundGray = "#1e293b",
            Surface = "#1e293b",
            DrawerBackground = "#1e293b",
            DrawerText = "#f1f5f9",
            DrawerIcon = "#94a3b8",
            AppbarBackground = "#0f172a",
            AppbarText = "#f1f5f9",
            LinesDefault = "#334155",
            LinesInputs = "#334155",
            TableLines = "#334155",
            Divider = "#334155",
            DividerLight = "#1e293b"
        },
        LayoutProperties = new LayoutProperties {
            DefaultBorderRadius = "12px"
        },
        Typography = new Typography {
            Default = new DefaultTypography {
                FontFamily = ["Inter", "Roboto", "Segoe UI", "Helvetica Neue", "Helvetica", "Arial", "sans-serif"]
            }
        }
    };
}
