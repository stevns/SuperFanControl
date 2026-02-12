using Grpc.Core;
using SuperFanControl.Common.Protos;
using SuperFanControl.Common;
using System.Threading.Tasks;
using System;

namespace SuperFanControl.Service;

public class FanControlServiceImpl : FanControlService.FanControlServiceBase
{
    private readonly Worker _worker;

    public FanControlServiceImpl(Worker worker)
    {
        _worker = worker;
    }

    public override Task<CommandResponse> UpdateConfiguration(ConfigData request, ServerCallContext context)
    {
        // Ensure we only call the Windows-only SecurityVault on Windows
        if (!OperatingSystem.IsWindows())
        {
            return Task.FromResult(new CommandResponse
            {
                Success = false,
                Message = "SecurityVault.Decrypt is only supported on Windows. UpdateConfiguration requires Windows."
            });
        }

        // 1. Decrypt the password from the UI package
        string password = SecurityVault.Decrypt(request.EncryptedPassword.ToByteArray());

        // 2. Pass the network info AND the new Buffer value to the worker logic
        _worker.UpdateSettings(
            request.BmcIp,
            request.BmcUsername,
            password,
            request.PollingIntervalSeconds,
            request.HysteresisBufferCelsius // Added this parameter
        );

        return Task.FromResult(new CommandResponse
        {
            Success = true,
            Message = "Service settings and hysteresis buffer updated."
        });
    }

    // Handles the requested split threshold logic for lower limits
    public override Task<CommandResponse> SetLowerThresholds(ThresholdRequest request, ServerCallContext context)
    {
        // Calls: ipmitool sensor thresh <fan> lower <lnr> <lcr> <lnc>
        _worker.SetLowerThresholds(request.FanName, request.Val1, request.Val2, request.Val3);
        return Task.FromResult(new CommandResponse { Success = true, Message = $"Lower limits applied to {request.FanName}" });
    }

    // Handles the requested split threshold logic for upper limits
    public override Task<CommandResponse> SetUpperThresholds(ThresholdRequest request, ServerCallContext context)
    {
        // Calls: ipmitool sensor thresh <fan> upper <unc> <ucr> <unr>
        _worker.SetUpperThresholds(request.FanName, request.Val1, request.Val2, request.Val3);
        return Task.FromResult(new CommandResponse { Success = true, Message = $"Upper limits applied to {request.FanName}" });
    }
}