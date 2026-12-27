using System;
using System.Reflection;

// Shown in the exe's Properties → Details and used by Windows for the publisher and product names.
[assembly: AssemblyTitle("Öz Geçmiş Asistanı / CV Assistant")]
[assembly: AssemblyDescription("Ekran okuyucu uyumlu öz geçmiş hazırlama programı / Screen reader friendly CV builder")]
[assembly: AssemblyProduct("Öz Geçmiş Asistanı")]
[assembly: AssemblyCompany(AppInfo.Publisher)]
[assembly: AssemblyCopyright(AppInfo.Copyright)]
// Calendar versioning: year.month.patch. The first release of December 2026 is 2026.12, shown without the trailing .0.
[assembly: AssemblyVersion("2026.12.1.0")]
[assembly: AssemblyFileVersion("2026.12.1.0")]
[assembly: AssemblyInformationalVersion("2026.12.1")]
// csc.exe does not emit this attribute; without it .NET treats the app as legacy and disables accessibility improvements.
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

internal static class AppInfo
{
    public const string Publisher = "Selçuk Uçar";
    public const string Copyright = "© 2026 Selçuk Uçar";
    public const string License = "MIT";

    public static string Product { get { return L.T("Öz Geçmiş Asistanı", "CV Assistant"); } }

    public static Version Version { get { return typeof(AppInfo).Assembly.GetName().Version; } }

    /// <summary>The version as users see it: 2026.12, or 2026.12.1 for a patch release.</summary>
    public static string DisplayVersion { get { return Display(Version); } }

    public static string Display(Version version)
    {
        return version.Build > 0 ? version.ToString(3) : version.ToString(2);
    }
}
