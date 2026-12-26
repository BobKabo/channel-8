using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Channel8.Engine;

internal static partial class Native
{
    private const uint ExecutionContinuous = 0x80000000;
    private const uint ExecutionSystemRequired = 0x1;
    private const uint ExecutionDisplayRequired = 0x2;
    private const uint MonitorNearest = 2;

    /// <summary><c>profiler_result_t</c> aus OBS (util/source-profiler.h).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct ProfilerResult
    {
        public ulong TickAvg, TickMax, RenderAvg, RenderMax, RenderGpuAvg, RenderGpuMax, RenderSum, RenderGpuSum;
        public double AsyncInput, AsyncRendered;
        public ulong AsyncInputBest, AsyncInputWorst, AsyncRenderedBest, AsyncRenderedWorst;
    }

    // Was ObsKit.NET nicht nach außen gibt
    [LibraryImport("obs")]
    public static partial void source_profiler_enable([MarshalAs(UnmanagedType.U1)] bool enable);

    [LibraryImport("obs")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool source_profiler_fill_result(nint source, ref ProfilerResult result);

    [LibraryImport("obs", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint obs_get_source_properties(string id);

    [LibraryImport("obs")]
    public static partial void obs_properties_destroy(nint properties);

    [LibraryImport("obs")]
    public static partial void obs_properties_apply_settings(nint properties, nint settings);

    [LibraryImport("obs", StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint obs_properties_get(nint properties, string name);

    [LibraryImport("obs")]
    public static partial nuint obs_property_list_item_count(nint property);

    [LibraryImport("obs")]
    [return: MarshalAs(UnmanagedType.U1)]
    public static partial bool obs_property_list_item_disabled(nint property, nuint index);

    [LibraryImport("obs")]
    public static partial long obs_property_list_item_int(nint property, nuint index);

    [LibraryImport("obs")]
    public static partial nint obs_property_list_item_string(nint property, nuint index);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint window, uint flags);

    [LibraryImport("kernel32.dll")]
    private static partial uint SetThreadExecutionState(uint flags);

    public static nint MonitorOf(nint window) => MonitorFromWindow(window, MonitorNearest);

    /// <summary>Bildschirm anlassen. Gilt für den aufrufenden Thread, also immer vom selben rufen.</summary>
    public static void KeepAwake(bool on) =>
        SetThreadExecutionState(on ? ExecutionContinuous | ExecutionSystemRequired | ExecutionDisplayRequired : ExecutionContinuous);

    /// <summary>Hat der Nutzer Kameras (dazu zählen Capture Cards) für Desktop-Programme in Windows abgeschaltet?</summary>
    public static bool IsCameraBlocked()
    {
        const string path = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\webcam";
        return IsDenied(Registry.LocalMachine, path) || IsDenied(Registry.CurrentUser, path) || IsDenied(Registry.CurrentUser, path + @"\NonPackaged");
    }

    private static bool IsDenied(RegistryKey root, string path)
    {
        using var key = root.OpenSubKey(path);
        return key?.GetValue("Value") is "Deny";
    }
}
