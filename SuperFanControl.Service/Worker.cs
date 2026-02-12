using Google.Protobuf.WellKnownTypes;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace SuperFanControl.Service;

public class Worker : BackgroundService
{
    private readonly ILogger<Worker> _logger;

    // Configuration variables
    private string _ip = "192.168.0.45";
    private string _user = "ADMIN";
    private string _pass = "ADMIN";
    private TimeSpan _pollingInterval = TimeSpan.FromSeconds(20);

    // Hysteresis Settings
    private int _lastSetSpeed = 0;
    private int _hysteresisBuffer = 5; // Fans won't slow down until temp drops this many degrees below threshold

    public Worker(ILogger<Worker> logger)
    {
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("SuperFan Service starting...");

        // On Start: Set BMC to Full Mode (Required for manual duty cycle control)
        RunIpmiCommand("raw 0x30 0x45 0x01 0x01");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                int currentTemp = GetCpuTemp();
                int requiredSpeed = CalculateRequiredSpeedWithBuffer(currentTemp);

                // Only send command if the speed actually needs to change
                if (requiredSpeed != _lastSetSpeed)
                {
                    _logger.LogInformation($"Temp: {currentTemp}°C. Logic suggests {requiredSpeed}%. Adjusting zones...");

                    // Zone 0: CPU/System fans (Numbered FAN1, FAN2, etc.)
                    RunIpmiCommand($"raw 0x30 0x70 0x66 0x01 0x00 0x{requiredSpeed:X2}");

                    // Zone 1: Peripheral fans (Lettered FANA, FANB, etc.)
                    // Note: You can give this a different speed if you want to keep HDDs at a steady 30%
                    RunIpmiCommand($"raw 0x30 0x70 0x66 0x01 0x01 0x{requiredSpeed:X2}");

                    _lastSetSpeed = requiredSpeed;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Critical error in fan loop: {ex.Message}");
            }

            await Task.Delay(_pollingInterval, stoppingToken);
        }
    }

    private int CalculateRequiredSpeedWithBuffer(int temp)
    {
        // 1. Emergency Overrides (Safety First)
        if (temp >= 90) return 100;
        if (temp >= 85) return 90;
        if (temp >= 80) return 80;
        if (temp >= 75) return 70;

        // 2. High Load Threshold (70-75°C Range)
        // If we are already at 60% speed, stay there until temp is below (70 - buffer)
        if (_lastSetSpeed >= 60)
        {
            if (temp < (70 - _hysteresisBuffer)) return 15; // Target silent
            return 60; // Stay at 60% for now
        }

        // 3. Normal Trigger
        if (temp >= 70) return 60;

        // 4. Default State
        return 15;
    }

    private int GetCpuTemp()
    {
        string output = RunIpmiCommand("sdr list full");
        var match = Regex.Match(output, @"CPU Temp\s+\| (\d+)");

        if (match.Success) return int.Parse(match.Groups[1].Value);

        _logger.LogWarning("Could not read CPU Temp. Falling back to 50°C safety value.");
        return 50;
    }

    private string RunIpmiCommand(string args)
    {
        // Added -L ADMINISTRATOR and -C 3 based on your successful test
        var psi = new ProcessStartInfo("ipmitool.exe", $"-I lanplus -H {_ip} -U {_user} -P {_pass} -L ADMINISTRATOR -C 3 {args}")
        {
            RedirectStandardOutput = true,
            CreateNoWindow = true,
            UseShellExecute = false
        };

        using var process = Process.Start(psi);
        string result = process?.StandardOutput.ReadToEnd() ?? "";
        process?.WaitForExit();
        return result;
    }

    // Called by the gRPC service when you hit "Save" in the UI
    public void UpdateSettings(string ip, string user, string pass, int interval, int buffer)
    {
        _ip = ip;
        _user = user;
        _pass = pass;
        _pollingInterval = TimeSpan.FromSeconds(interval);
        _hysteresisBuffer = buffer; // Make sure you have: private int _hysteresisBuffer = 5; at the top of Worker.cs
        _logger.LogInformation("Worker settings updated: Polling every {interval}s with {buffer}°C buffer.", interval, buffer);
    }

    // SPLIT THRESHOLD COMMANDS (Modified to accept specific values from UI)
    public void SetLowerThresholds(string fanName, int lnr, int lcr, int lnc)
    {
        RunIpmiCommand($"sensor thresh {fanName} lower {lnr} {lcr} {lnc}");
    }

    public void SetUpperThresholds(string fanName, int unc, int ucr, int unr)
    {
        RunIpmiCommand($"sensor thresh {fanName} upper {unc} {ucr} {unr}");
    }

    // SAFETY WATCHDOG: When the service stops, return fans to BMC control
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Service stopping. Returning fans to Automatic/Standard mode.");
        RunIpmiCommand("raw 0x30 0x45 0x01 0x00"); // 0x00 = Standard Mode
        await base.StopAsync(cancellationToken);
    }
}