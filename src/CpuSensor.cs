using LibreHardwareMonitor.Hardware;

namespace TtDisplay;

/// <summary>CPU temperature via LibreHardwareMonitor. Needs admin (and the PawnIO driver on current CPUs).</summary>
sealed class CpuSensor : IDisposable
{
    readonly Computer _pc = new() { IsCpuEnabled = true };

    public CpuSensor() => _pc.Open();

    public double? Read()
    {
        double? best = null, any = null;
        foreach (var hw in _pc.Hardware)
        {
            hw.Update();
            foreach (var s in hw.Sensors)
            {
                if (s.SensorType != SensorType.Temperature || s.Value is not > 0) continue;
                double v = s.Value.Value;
                any = Math.Max(any ?? v, v);
                if (s.Name is "Core (Tctl/Tdie)" or "CPU Package" or "Tctl/Tdie" or "Core Max") best = Math.Max(best ?? v, v);
            }
        }
        return best ?? any;
    }

    public void Dispose() => _pc.Close();
}
