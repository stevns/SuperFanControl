using System;
using System.ComponentModel;
using System.Windows;
using System.Net.Http;
using Grpc.Net.Client;
using SuperFanControl.Common.Protos;
using SuperFanControl.Common;

namespace SuperFanControl.TrayApp;

public partial class MainWindow : Window
{
    private FanControlService.FanControlServiceClient _client = null!;

    public MainWindow()
    {
        InitializeComponent();
        SetupGrpcConnection();
    }

    private void SetupGrpcConnection()
    {
        // This is the 'Handshake' logic for Named Pipes in.NET 10
        var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (context, token) =>
            {
                var pipeName = "SuperFanControlPipe";
                var stream = new System.IO.Pipes.NamedPipeClientStream(".", pipeName, System.IO.Pipes.PipeDirection.InOut, System.IO.Pipes.PipeOptions.Asynchronous);
                await stream.ConnectAsync(token);
                return stream;
            }
        };

        // We use 'http://localhost' as a placeholder; the Pipe does the actual work
        var channel = GrpcChannel.ForAddress("http://localhost", new GrpcChannelOptions { HttpHandler = handler });
        _client = new FanControlService.FanControlServiceClient(channel);
    }

    private async void BtnSave_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // 1. Encrypt password using our Common project bridge
            byte[] encryptedBytes = SecurityVault.Encrypt(TxtPass.Password);

            // 2. Build the message package
            var config = new ConfigData
            {
                BmcIp = TxtIp.Text,
                BmcUsername = TxtUser.Text,
                EncryptedPassword = Google.Protobuf.ByteString.CopyFrom(encryptedBytes),
                PollingIntervalSeconds = int.Parse(TxtInterval.Text),
                HysteresisBufferCelsius = int.Parse(TxtBuffer.Text)
            };

            // 3. Send it to the Service
            var response = await _client.UpdateConfigurationAsync(config);

            if (response.Success)
            {
                MessageBox.Show(response.Message, "Success");
                this.Hide();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not connect to Service. Is it running? Error: {ex.Message}");
        }
    }

    // Command 1: Sets only the Lower Limits (lnr, lcr, lnc)
    private async void BtnLowerThresh_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var req = new ThresholdRequest { FanName = TxtTargetFan.Text, Val1 = 100, Val2 = 200, Val3 = 300 };
            var res = await _client.SetLowerThresholdsAsync(req);
            MessageBox.Show(res.Message);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }

    // Command 2: Sets only the Upper Limits (unc, ucr, unr)
    private async void BtnUpperThresh_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var req = new ThresholdRequest { FanName = TxtTargetFan.Text, Val1 = 25300, Val2 = 25400, Val3 = 25500 };
            var res = await _client.SetUpperThresholdsAsync(req);
            MessageBox.Show(res.Message);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }

    private void MyNotifyIcon_TrayMouseDoubleClick(object sender, RoutedEventArgs e)
    {
        this.Show();
        this.WindowState = WindowState.Normal;
        this.Activate();
    }

    // Added missing handler for Window.StateChanged referenced in XAML
    private void Window_StateChanged(object sender, EventArgs e)
    {
        if (this.WindowState == WindowState.Minimized)
        {
            // Hide window when minimized so it goes to tray
            this.Hide();
        }
        else if (this.WindowState == WindowState.Normal)
        {
            // Ensure window is visible again when restored
            this.Show();
            this.Activate();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = true;
        this.Hide();
    }
}