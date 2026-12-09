using System;
using System.Linq;
using LibreHardwareMonitor.Hardware;

namespace MicroMonitor;

/// <summary>
/// Lettura dei sensori con LibreHardwareMonitor.
/// I sensori vengono cercati una volta sola e poi riletti direttamente;
/// la scheda madre (lenta da interrogare) viene aperta solo se la CPU non espone la propria temperatura.
/// </summary>
public static class HardwareMonitor
{
    private static readonly string[] CpuTempNames =
    [
        "Core (Tctl/Tdie)", "CPU (Tctl/Tdie)", "Tctl", "Tdie", "CPU Package", "Package",
        "Core Max", "CPU Core", "Core Average", "CPU Die", "CPU"
    ];

    private static readonly object _lock = new();
    private static Computer? _computer;
    private static IHardware? _cpu, _gpu, _mobo;
    private static ISensor? _cpuLoad, _cpuTemp, _gpuLoad, _gpuTemp;
    private static int _readsSinceDiscovery;
    private static bool _moboTried;

    private static void Initialize()
    {
        if (_computer != null) return;

        _computer = new Computer
        {
            IsCpuEnabled = true,
            IsGpuEnabled = true,
            IsMemoryEnabled = false,
            IsMotherboardEnabled = false, // attivata solo se serve
            IsControllerEnabled = false,
            IsNetworkEnabled = false,
            IsStorageEnabled = false,
            IsPsuEnabled = false,
            IsBatteryEnabled = false,
        };
        _computer.Open();
        FindHardware();
    }

    private static void FindHardware()
    {
        _cpu = _computer!.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
        _gpu = _computer.Hardware.FirstOrDefault(h => h.HardwareType.ToString().StartsWith("Gpu", StringComparison.OrdinalIgnoreCase));
        _mobo = _computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Motherboard);
        _cpuLoad = _cpuTemp = _gpuLoad = _gpuTemp = null;
    }

    public static (float? CpuLoad, float? CpuTemp, float? GpuLoad, float? GpuTemp) Read()
    {
        lock (_lock)
        {
            Initialize();

            _cpu?.Update();
            _gpu?.Update();
            if (_mobo != null)
            {
                foreach (var sub in _mobo.SubHardware) sub.Update();
            }

            // Ricerca dei sensori: al primo giro, e ogni tanto finché ne manca qualcuno.
            bool missing = _cpuLoad == null || _cpuTemp == null || _gpuLoad == null || _gpuTemp == null;
            if (missing && (_readsSinceDiscovery++ % 15 == 0)) Discover();

            float? cpuLoad = _cpuLoad?.Value;
            float? cpuTemp = Positive(_cpuTemp);
            float? gpuLoad = _gpuLoad?.Value;
            float? gpuTemp = Positive(_gpuTemp);

            return (cpuLoad, cpuTemp, gpuLoad, gpuTemp);
        }
    }

    private static void Discover()
    {
        _cpuLoad ??= Pick(_cpu, SensorType.Load, "CPU Total", "Total");
        _gpuLoad ??= Pick(_gpu, SensorType.Load, "GPU Core", "Core", "D3D 3D");
        _gpuTemp ??= Pick(_gpu, SensorType.Temperature, "GPU Core", "Core", "Hot Spot");
        _cpuTemp ??= PickTemp(_cpu);

        if (_cpuTemp == null && _mobo != null)
        {
            foreach (var sub in _mobo.SubHardware)
            {
                _cpuTemp = PickTemp(sub);
                if (_cpuTemp != null) break;
            }
        }

        // La CPU non dà la temperatura: proviamo (una volta) con il chip della scheda madre.
        if (_cpuTemp == null && !_moboTried && _computer != null)
        {
            _moboTried = true;
            _computer.IsMotherboardEnabled = true;
            _mobo = _computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Motherboard);
            if (_mobo != null)
            {
                foreach (var sub in _mobo.SubHardware)
                {
                    sub.Update();
                    _cpuTemp = PickTemp(sub);
                    if (_cpuTemp != null) break;
                }
            }
        }
    }

    private static ISensor? Pick(IHardware? hw, SensorType type, params string[] names)
    {
        if (hw == null) return null;
        var sensors = hw.Sensors.Where(s => s.SensorType == type).ToArray();
        foreach (string name in names)
        {
            var match = sensors.FirstOrDefault(s => s.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
        }
        return sensors.FirstOrDefault(s => s.Value > 0);
    }

    private static ISensor? PickTemp(IHardware? hw)
    {
        if (hw == null) return null;
        var sensors = hw.Sensors.Where(s => s.SensorType == SensorType.Temperature && s.Value > 0).ToArray();
        foreach (string name in CpuTempNames)
        {
            var match = sensors.FirstOrDefault(s => s.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
            if (match != null) return match;
        }
        return sensors.FirstOrDefault();
    }

    private static float? Positive(ISensor? s) => s?.Value is float v && v > 0 ? v : null;

    public static void Shutdown()
    {
        lock (_lock)
        {
            _computer?.Close();
            _computer = null;
            _cpu = _gpu = _mobo = null;
            _cpuLoad = _cpuTemp = _gpuLoad = _gpuTemp = null;
        }
    }
}
