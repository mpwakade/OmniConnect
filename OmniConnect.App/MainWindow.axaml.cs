using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using InTheHand.Net;
using InTheHand.Net.Sockets;
using InTheHand.Net.Bluetooth;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Input.Platform;
using System.IO.Ports;

#if WINDOWS
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Rfcomm;
using Windows.Networking.Sockets;
#endif

namespace OmniConnect.App
{
    public partial class MainWindow : Window
    {
        private const string APP_UUID = "fa87c0d0-afac-11de-8a39-0800200c9a66"; // Custom App UUID
        private static readonly Guid StandardSerialPortServiceId = BluetoothService.SerialPort; // Standard SPP UUID

        private BluetoothClient? bluetoothClient;
        private Stream? networkStream;
        private StreamWriter? dataWriter;
        private StreamReader? dataReader;
        private bool isConnected = false;
        private List<BluetoothDeviceInfo> discoveredDevices = new List<BluetoothDeviceInfo>();

#if WINDOWS
        private StreamSocket? uwpSocket;
#endif

        private DatabaseService dbService;

        private SerialPort serialPort = new SerialPort();
        private bool isUsbMode = false;

        public MainWindow()
        {
            InitializeComponent();

            dbService = new DatabaseService();
            _ = dbService.InitializeAsync();

            currentCommandTag = EdcCommands.MONEY_ADD_COMMAND;
            UpdateUiForCommand(currentCommandTag);
        }

        private void ToggleBtPopup_Click(object sender, RoutedEventArgs e)
        {
            popBluetooth.IsOpen = !popBluetooth.IsOpen;
            popSerial.IsOpen = false;
        }

        private void ToggleSerialPopup_Click(object sender, RoutedEventArgs e)
        {
            popSerial.IsOpen = !popSerial.IsOpen;
            popBluetooth.IsOpen = false;
        }

        private void ModeSwitch_Click(object sender, RoutedEventArgs e)
        {
            isUsbMode = radModeUsb.IsChecked == true;
            pnlNavBluetooth.IsVisible = !isUsbMode;
            pnlNavUsb.IsVisible = isUsbMode;
            pnlFormBluetooth.IsVisible = !isUsbMode;
            pnlFormUsb.IsVisible = isUsbMode;
            btnBluetooth.IsVisible = !isUsbMode;
            btnSerial.IsVisible = isUsbMode;
        }

        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag != null)
            {
                txtCurrentCommand.Text = rb.Content?.ToString() ?? "Unknown Command";
                currentCommandTag = rb.Tag.ToString() ?? "";
                if (!string.IsNullOrEmpty(currentCommandTag))
                {
                    UpdateUiForCommand(currentCommandTag);
                }
            }
        }

        private void UpdateUiForCommand(string command)
        {
            pnlAmount.IsVisible = true;
            pnlCardScheme.IsVisible = true;
            pnlServiceId.IsVisible = true;
            pnlServiceData.IsVisible = true;
            pnlCardToken.IsVisible = true;
            pnlTxnSubType.IsVisible = true;
            pnlRRN.IsVisible = false;
            pnlDeviceId.IsVisible = false;
            pnlShiftId.IsVisible = false;
            pnlEnquiryTxn.IsVisible = false;
            pnlFundingSource.IsVisible = false;
            pnlPgIdentifier.IsVisible = false;
            pnlReconcileData.IsVisible = false;
            
            txtAmount.IsEnabled = true;
            txtServiceId.Text = "null";

            switch (command)
            {
                case EdcCommands.MONEY_ADD_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlAmount.IsVisible = true;
                    pnlRRN.IsVisible = true;
                    pnlServiceId.IsVisible = true;
                    pnlCardToken.IsVisible = true;
                    pnlCardScheme.IsVisible = true;
                    pnlFundingSource.IsVisible = true;
                    pnlPgIdentifier.IsVisible = true;
                    pnlServiceData.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    txtDeviceId.Text = "PSN" + new Random().Next(10000, 99999).ToString();
                    txtServiceId.Text = "FF01";
                    txtShiftId.Text = "1";
                    txtCardScheme.Text = "rupay"; 
                    txtFundingSource.Text = "02";
                    txtPgIdentifier.Text = "Mindgate";
                    txtAmount.Text = "";
                    txtRRN.Text = "null";
                    break;

                case EdcCommands.SERVICE_READ_COMMAND:
                case EdcCommands.ONLINE_BALANCE_ENQUIRY_COMMAND:
                case EdcCommands.BALANCE_SYNC_COMMAND:
                case EdcCommands.BULK_STATUS_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlAmount.IsVisible = false; 
                    pnlCardScheme.IsVisible = false;
                    pnlServiceData.IsVisible = false;
                    pnlCardToken.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    txtServiceId.Text = "FF01";
                    txtAmount.Text = "00";
                    txtDeviceId.Text = "PSN" + new Random().Next(10000, 99999).ToString();
                    break;
                    
                case EdcCommands.STATUS_CHECK_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlEnquiryTxn.IsVisible = true;
                    pnlAmount.IsVisible = false; 
                    pnlCardScheme.IsVisible = false;
                    pnlServiceId.IsVisible = false;
                    pnlServiceData.IsVisible = false;
                    pnlCardToken.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    txtAmount.Text = "00";
                    txtDeviceId.Text = "PSN" + new Random().Next(10000, 99999).ToString();
                    txtShiftId.Text = "1";
                    txtEnquiryTxn.Text = ""; 
                    break;
                
                case EdcCommands.SETTLEMENT_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlServiceId.IsVisible = true;
                    pnlAmount.IsVisible = false; 
                    pnlCardScheme.IsVisible = false;
                    pnlServiceData.IsVisible = false;
                    pnlCardToken.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    pnlEnquiryTxn.IsVisible = false;
                    pnlReconcileData.IsVisible = false;
                    txtAmount.Text = "00";
                    txtDeviceId.Text = "PSN" + new Random().Next(10000, 99999).ToString();
                    txtServiceId.Text = "FF01";
                    txtShiftId.Text = "1";
                    break;

                case EdcCommands.OFFLINE_PURCHASE_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlAmount.IsVisible = true;
                    pnlServiceData.IsVisible = true;
                    pnlServiceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlCardToken.IsVisible = true;
                    pnlCardScheme.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    pnlEnquiryTxn.IsVisible = false;
                    pnlRRN.IsVisible = false;
                    txtDeviceId.Text = "PSN" + new Random().Next(10000, 99999).ToString();
                    txtServiceId.Text = "FF01";
                    txtShiftId.Text = "1";
                    txtAmount.Text = ""; 
                    txtServiceData.Text = ""; 
                    txtCardToken.Text = ""; 
                    break;

                case EdcCommands.UPDATE_AREA_OFFLINE_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlServiceData.IsVisible = true;
                    pnlServiceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlAmount.IsVisible = false;
                    pnlCardScheme.IsVisible = false;
                    pnlCardToken.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    pnlEnquiryTxn.IsVisible = false;
                    pnlRRN.IsVisible = false;
                    pnlFundingSource.IsVisible = false;
                    pnlPgIdentifier.IsVisible = false;
                    txtDeviceId.Text = "DEVICEUUID";
                    txtServiceId.Text = ""; 
                    txtShiftId.Text = "1";
                    break;

                case EdcCommands.PIN_SET_MONEY_UPDATE_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlServiceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlCardToken.IsVisible = true;
                    pnlAmount.IsVisible = false;
                    pnlCardScheme.IsVisible = false;
                    pnlServiceData.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    pnlEnquiryTxn.IsVisible = false;
                    pnlRRN.IsVisible = false;
                    pnlFundingSource.IsVisible = false;
                    pnlPgIdentifier.IsVisible = false;
                    txtDeviceId.Text = "PSN" + new Random().Next(10000, 99999).ToString();
                    txtServiceId.Text = "FF01";
                    txtShiftId.Text = "1";
                    txtCardToken.Text = ""; 
                    break;

                case EdcCommands.CREATE_SERVICE_COMMAND:
                case EdcCommands.BLOCK_SERVICE_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlServiceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlAmount.IsVisible = false;
                    pnlCardScheme.IsVisible = false;
                    pnlCardToken.IsVisible = false;
                    pnlServiceData.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    pnlEnquiryTxn.IsVisible = false;
                    pnlRRN.IsVisible = false;
                    pnlFundingSource.IsVisible = false;
                    pnlPgIdentifier.IsVisible = false;
                    txtDeviceId.Text = "DEVICEUUID";
                    txtServiceId.Text = ""; 
                    txtShiftId.Text = "1";
                    break;

                case EdcCommands.RECONCILE_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlServiceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlReconcileData.IsVisible = true;
                    pnlAmount.IsVisible = false;
                    pnlCardScheme.IsVisible = false;
                    pnlServiceData.IsVisible = false;
                    pnlCardToken.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    pnlEnquiryTxn.IsVisible = false;
                    pnlRRN.IsVisible = false;
                    pnlFundingSource.IsVisible = false;
                    pnlPgIdentifier.IsVisible = false;
                    txtDeviceId.Text = "PSN" + new Random().Next(10000, 99999).ToString();
                    txtServiceId.Text = "FF01";
                    txtShiftId.Text = "1";
                    txtRecPositiveCount.Text = "";
                    txtRecPositiveTotal.Text = "";
                    txtRecTopUpPositiveCount.Text = "";
                    txtRecTopUpPositiveTotal.Text = "";
                    break;

                case EdcCommands.TXN_CANCELLED_COMMAND:
                    pnlDeviceId.IsVisible = true;
                    pnlShiftId.IsVisible = true;
                    pnlEnquiryTxn.IsVisible = true;
                    pnlAmount.IsVisible = false;
                    pnlCardScheme.IsVisible = false;
                    pnlServiceId.IsVisible = false;
                    pnlServiceData.IsVisible = false;
                    pnlCardToken.IsVisible = false;
                    pnlTxnSubType.IsVisible = false;
                    pnlReconcileData.IsVisible = false;
                    pnlRRN.IsVisible = false;
                    pnlFundingSource.IsVisible = false;
                    pnlPgIdentifier.IsVisible = false;
                    txtDeviceId.Text = "PSN" + new Random().Next(10000, 99999).ToString();
                    txtShiftId.Text = "1";
                    txtEnquiryTxn.Text = ""; 
                    break;
            }
        }
        
        private async void Connect_Click(object sender, RoutedEventArgs e)
        {
            await ConnectToDevice();
        }

        private void Disconnect_Click(object sender, RoutedEventArgs e)
        {
            DisconnectFromDevice();
        }

        private async Task ConnectToDevice()
        {
            try
            {
                string deviceAddress = txtDeviceAddress?.Text?.Trim() ?? "";
                if (string.IsNullOrEmpty(deviceAddress))
                {
                    Log("⚠ Please enter a Bluetooth device address.");
                    return;
                }

                txtConnectionStatus.Text = "• Connecting...";
                txtConnectionStatus.Foreground = Brushes.Yellow;

                Log("🔌 Connecting to Bluetooth device...");

                var matchedDevice = discoveredDevices.FirstOrDefault(d => d.DeviceAddress.ToString("C") == deviceAddress || d.DeviceAddress.ToString() == deviceAddress.Replace(":", ""));
                
                BluetoothAddress addr;
                if (matchedDevice != null) {
                    addr = matchedDevice.DeviceAddress;
                } else if (!BluetoothAddress.TryParse(deviceAddress.Replace(":", ""), out addr)) {
                    Log("❌ Invalid Bluetooth address format.");
                    UpdateConnectionStatus(false);
                    return;
                }

#if WINDOWS
                var uwpDevice = await BluetoothDevice.FromBluetoothAddressAsync(BitConverter.ToUInt64(addr.ToByteArray(), 0));
                if (uwpDevice == null) {
                    Log("❌ Failed to resolve Bluetooth device from address.");
                    UpdateConnectionStatus(false);
                    return;
                }
                
                RfcommDeviceService? rfcommService = null;

                // 1. Try Standard SPP UUID
                var serviceIdSpp = RfcommServiceId.FromUuid(StandardSerialPortServiceId);
                var rfcommServicesSpp = await uwpDevice.GetRfcommServicesForIdAsync(serviceIdSpp, BluetoothCacheMode.Uncached);
                if (rfcommServicesSpp.Services.Count > 0)
                {
                    rfcommService = rfcommServicesSpp.Services[0];
                    Log("✅ Found Standard SPP Service.");
                }
                else
                {
                    // 2. Try Custom App UUID
                    var serviceIdCustom = RfcommServiceId.FromUuid(new Guid(APP_UUID));
                    var rfcommServicesCustom = await uwpDevice.GetRfcommServicesForIdAsync(serviceIdCustom, BluetoothCacheMode.Uncached);
                    if (rfcommServicesCustom.Services.Count > 0)
                    {
                        rfcommService = rfcommServicesCustom.Services[0];
                        Log("✅ Found Custom App Service.");
                    }
                    else
                    {
                        // 3. Last Resort
                        var allServices = await uwpDevice.GetRfcommServicesAsync(BluetoothCacheMode.Uncached);
                        if (allServices.Services.Count > 0)
                        {
                            rfcommService = allServices.Services[0];
                            Log("⚠ Attempting to connect to the first available service.");
                        }
                    }
                }

                if (rfcommService == null) {
                    Log("❌ No SPP or compatible service found on this device.");
                    UpdateConnectionStatus(false);
                    return;
                }

                uwpSocket = new StreamSocket();
                try
                {
                    await uwpSocket.ConnectAsync(rfcommService.ConnectionHostName, rfcommService.ConnectionServiceName);
                }
                catch (Exception ex)
                {
                    Log($"⚠ Initial connection failed: {ex.Message}");
                    if (rfcommService.ServiceId.Uuid.ToString() == APP_UUID && rfcommServicesSpp.Services.Count > 0)
                    {
                        Log("🔄 Retrying with Standard SPP Service...");
                        rfcommService = rfcommServicesSpp.Services[0];
                        uwpSocket.Dispose();
                        uwpSocket = new StreamSocket();
                        await uwpSocket.ConnectAsync(rfcommService.ConnectionHostName, rfcommService.ConnectionServiceName);
                    }
                    else
                    {
                        throw;
                    }
                }

                dataReader = new StreamReader(uwpSocket.InputStream.AsStreamForRead(), Encoding.UTF8);
                dataWriter = new StreamWriter(uwpSocket.OutputStream.AsStreamForWrite(), Encoding.UTF8) { AutoFlush = true };
#else
                bluetoothClient = new BluetoothClient();

                await Task.Run(() => 
                {
                    try {
                        bluetoothClient.Connect(addr, StandardSerialPortServiceId);
                    } catch {
                        // Fallback to explicit port 1 if SDP fails
                        var fallbackEp = new BluetoothEndPoint(addr, StandardSerialPortServiceId, 1);
                        bluetoothClient.Connect(fallbackEp);
                    }
                });

                networkStream = bluetoothClient.GetStream();
                dataReader = new StreamReader(networkStream, Encoding.UTF8);
                dataWriter = new StreamWriter(networkStream, Encoding.UTF8) { AutoFlush = true };
#endif
                
                isConnected = true;
                UpdateConnectionStatus(true);
                Log("🔌 Bluetooth connected successfully.");

                _ = Task.Run(() => ListenForData());
                popBluetooth.IsOpen = false;
            }
            catch (Exception ex)
            {
                Log($"❌ Failed to connect: {ex.Message}");
                UpdateConnectionStatus(false);
            }
        }

        private void UpdateConnectionStatus(bool connected)
        {
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (connected)
                {
                    txtConnectionStatus.Text = "• Connected";
                    if (this.TryFindResource("StateConnected", out var res) && res is SolidColorBrush brush)
                    {
                        txtConnectionStatus.Foreground = brush;
                        if (btIcon != null) btIcon.Fill = brush;
                    }
                    
                    btnConnect.IsVisible = false;
                    btnDisconnect.IsVisible = true;
                }
                else
                {
                    txtConnectionStatus.Text = "• Not Connected";
                    if (this.TryFindResource("StateDisconnected", out var res) && res is SolidColorBrush brush)
                    {
                        txtConnectionStatus.Foreground = brush;
                        if (btIcon != null) btIcon.Fill = brush;
                    }

                    btnConnect.IsVisible = true;
                    btnDisconnect.IsVisible = false;
                }
            });
        }

        private void HandleIncomingMessage(string json)
        {
            try
            {
                var message = JsonSerializer.Deserialize<BaseMessage>(json);
                if (message?.P1 == null) return;

                if (message.P1.ResponseData != null)
                {
                    Log($"✅ Received Response for Command: {message.P1.Command}");
                    var resp = message.P1.ResponseData;
                    
                    string status = "UNKNOWN";
                    if (resp.ResponseCode != null)
                    {
                        status = $"{resp.ResponseCode.Status?.Code} - {resp.ResponseCode.Status?.Message}";
                        Log($"   Status: {status}");
                    }
                    else
                    {
                        Log($"   Status: UNKNOWN");
                    }
                    
                    if (!string.IsNullOrEmpty(resp.RRN) && resp.RRN != "null") Log($"   RRN: {resp.RRN}");
                    if (!string.IsNullOrEmpty(resp.TransactionSrNo) && resp.TransactionSrNo != "null") Log($"   Txn Ref: {resp.TransactionSrNo}");
                    if (!string.IsNullOrEmpty(resp.TotalBalance) && resp.TotalBalance != "null") Log($"   Balance: {resp.TotalBalance}");
                    
                    _ = dbService.SaveResponseAsync(resp.TransactionSrNo ?? "", json, status);
                    return;
                }

                if (message.P1.RequestData != null)
                {
                    Log($"📩 Received Request from EDC: {message.P1.Command}");
                }
            }
            catch (Exception ex)
            {
                Log($"⚠ Error processing message: {ex.Message}");
            }
        }

        private async Task ListenForData()
        {
            try
            {
                char[] buffer = new char[4096];
                while (isConnected && dataReader != null)
                {
                    int bytesRead = await dataReader.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead > 0)
                    {
                        string receivedData = new string(buffer, 0, bytesRead);
                        await Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            Log($"📥 Received:\n{receivedData.Trim()}");
                            HandleIncomingMessage(receivedData);
                        });
                    }
                    else
                    {
                        Log("ℹ Remote device closed connection.");
                        await Dispatcher.UIThread.InvokeAsync(DisconnectFromDevice);
                        break;
                    }
                }
            }
            catch (Exception)
            {
                if (isConnected)
                {
                    await Dispatcher.UIThread.InvokeAsync(() => 
                    {
                        Log("❌ Connection lost or error receiving data.");
                        DisconnectFromDevice();
                    });
                }
            }
        }

        private async void SendRequest_Click(object sender, RoutedEventArgs e)
        {
            if (!isConnected || dataWriter == null)
            {
                Log("⚠ Bluetooth not connected.");
                return;
            }

            try
            {
                string commandCode = currentCommandTag;
                string txnId = DateTime.Now.ToString("yyyyMMddHHmmssfff");
                string accountingId = DateTime.Now.ToString("yyyyMMddHHmmssfff");
                string deviceId = "WIN-" + Guid.NewGuid().ToString().Substring(0, 8).ToUpper();
                string amount = txtAmount.Text ?? "100";
                string serviceId = txtServiceId.Text ?? "FF01";
                string shiftId = "1";
                string cardToken = txtCardToken.Text ?? "null";
                string cardScheme = txtCardScheme.Text ?? "null";
                string serviceData = txtServiceData.Text ?? "null";
                string txnSubType = txtTxnSubType.Text ?? "null";
                string parentDeviceTypeId = "1";
                string inquiryTxn = "null";
                string rrn = "null";
                string reconcileData = "null";

                if (txtEnquiryTxn != null) inquiryTxn = txtEnquiryTxn.Text ?? "null";
                if (txtRRN != null) rrn = txtRRN.Text ?? "null";

                if (commandCode == EdcCommands.MONEY_ADD_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? "";
                    amount = txtAmount.Text ?? "";
                    serviceId = txtServiceId.Text ?? "";
                    shiftId = txtShiftId.Text ?? "";
                    cardToken = txtCardToken.Text ?? "";
                    cardScheme = txtCardScheme.Text ?? "";
                    rrn = txtRRN?.Text ?? "null";

                    string pgId = txtPgIdentifier?.Text ?? "Mindgate";
                    string fundingSrc = txtFundingSource?.Text ?? "02";

                    var d8Obj = new 
                    {
                        pgIdentifier = pgId,
                        txnSubTypeId = (string?)null,
                        txnSubTypeDesc = (string?)null,
                        fundingSource = fundingSrc,
                        extTerminalId = (string?)null
                    };
                    txnSubType = JsonSerializer.Serialize(d8Obj); 
                    
                    serviceData = "null";
                    inquiryTxn = "null";
                }
                else if (commandCode == EdcCommands.SERVICE_READ_COMMAND || commandCode == EdcCommands.BALANCE_SYNC_COMMAND || commandCode == EdcCommands.ONLINE_BALANCE_ENQUIRY_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? "";
                    amount = "00";
                    shiftId = txtShiftId.Text ?? "";
                    
                    cardToken = "null";
                    cardScheme = "null";
                    serviceData = "null";
                    txnSubType = "null";
                    inquiryTxn = "null";
                    rrn = "null";
                }
                else if (commandCode == EdcCommands.STATUS_CHECK_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? "";
                    amount = "00";
                    shiftId = txtShiftId.Text ?? "";
                    inquiryTxn = txtEnquiryTxn?.Text ?? "";
                    
                    serviceId = "null"; 
                    cardToken = "null";
                    cardScheme = "null";
                    serviceData = "null";
                    txnSubType = "null";
                    rrn = "null";
                }
                else if (commandCode == EdcCommands.SETTLEMENT_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? "";
                    amount = "00";
                    shiftId = txtShiftId.Text ?? "";
                    serviceId = txtServiceId.Text ?? "";

                    accountingId = "";
                    parentDeviceTypeId = "1"; 
                    cardToken = ""; 

                    cardScheme = "null";
                    serviceData = "null";
                    txnSubType = "null";
                    inquiryTxn = "null";
                    rrn = "null";
                }
                else if (commandCode == EdcCommands.OFFLINE_PURCHASE_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? "";
                    amount = txtAmount.Text ?? "";     
                    serviceData = txtServiceData.Text ?? ""; 
                    serviceId = txtServiceId.Text ?? "";     
                    
                    shiftId = txtShiftId.Text ?? ""; 
                    cardToken = txtCardToken.Text ?? ""; 

                    cardScheme = "null"; 
                    txnSubType = "null"; 
                    inquiryTxn = "null"; 
                    rrn = "null";       
                }
                else if (commandCode == EdcCommands.BULK_STATUS_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? "";
                    amount = "00";
                    shiftId = txtShiftId.Text ?? "";
                    
                    serviceId = "null";
                    cardToken = "null";
                    cardScheme = "null"; 
                    serviceData = "null";
                    txnSubType = "null";
                    inquiryTxn = "null";
                    rrn = "null";
                }
                else if (commandCode == EdcCommands.UPDATE_AREA_OFFLINE_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? ""; 
                    serviceData = txtServiceData.Text ?? ""; 
                    serviceId = txtServiceId.Text ?? ""; 
                    shiftId = txtShiftId.Text ?? ""; 
                    amount = "null"; 
                    cardToken = "null";
                    cardScheme = "null";
                    txnSubType = "null";
                    inquiryTxn = "null";
                    rrn = "null";
                }
                else if (commandCode == EdcCommands.PIN_SET_MONEY_UPDATE_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? ""; 
                    serviceId = txtServiceId.Text ?? ""; 
                    shiftId = txtShiftId.Text ?? ""; 
                    cardToken = txtCardToken.Text ?? ""; 
                    amount = "00"; 
                    parentDeviceTypeId = "1"; 
                    cardScheme = "null";
                    serviceData = "null";
                    txnSubType = "null";
                    inquiryTxn = "null";
                    rrn = "null";
                }
                else if (commandCode == EdcCommands.CREATE_SERVICE_COMMAND || commandCode == EdcCommands.BLOCK_SERVICE_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? ""; 
                    serviceId = txtServiceId.Text ?? ""; 
                    shiftId = txtShiftId.Text ?? ""; 
                    amount = "null"; 
                    cardToken = "null";
                    cardScheme = "null";
                    serviceData = "null";
                    txnSubType = "null";
                    inquiryTxn = "null";
                    rrn = "null";
                }
                else if (commandCode == EdcCommands.RECONCILE_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? ""; 
                    serviceId = txtServiceId.Text ?? ""; 
                    shiftId = txtShiftId.Text ?? ""; 
                    amount = "00";
                    parentDeviceTypeId = "1";
                    accountingId = ""; 
                    cardToken = ""; 

                    var d12Obj = new 
                    {
                        positiveCount = txtRecPositiveCount.Text ?? "",
                        positiveTotal = txtRecPositiveTotal.Text ?? "",
                        topUpPositiveCount = txtRecTopUpPositiveCount.Text ?? "",
                        topUpPositiveTotal = txtRecTopUpPositiveTotal.Text ?? ""
                    };
                    reconcileData = JsonSerializer.Serialize(d12Obj);

                    cardScheme = "null";
                    serviceData = "null";
                    txnSubType = "null";
                    inquiryTxn = "null";
                    rrn = "null";
                }
                else if (commandCode == EdcCommands.TXN_CANCELLED_COMMAND)
                {
                    deviceId = txtDeviceId.Text ?? ""; 
                    shiftId = txtShiftId.Text ?? ""; 
                    inquiryTxn = txtEnquiryTxn?.Text ?? ""; 
                    
                    amount = "null";
                    serviceId = "null";
                    cardToken = "null";
                    cardScheme = "null"; 
                    serviceData = "null";
                    txnSubType = "null";
                    rrn = "null";
                }

                var request = new BaseMessage
                {
                    P1 = new PayloadContent
                    {
                        Command = commandCode,
                        RequestData = new InputData
                        {
                            Date = DateTime.Now.ToString("ddMMyyyy"),
                            Time = DateTime.Now.ToString("HHmmss"),
                            TxnSrNo = txnId,
                            DeviceId = deviceId,
                            Amount = amount,
                            ServiceData = serviceData,
                            TransactionSubType = txnSubType,
                            EnquiryTxn = inquiryTxn,
                            ServiceId = serviceId,
                            RRN = rrn,
                            AccountingID = accountingId,
                            ShiftID = shiftId,
                            ReconcileData = reconcileData,
                            CardTokenNumber = cardToken,
                            CardScheme = cardScheme,
                            ParentDeviceTypeId = parentDeviceTypeId
                        }
                    }
                };

                var reqData = request.P1.RequestData;
                if (reqData != null) {
                    request.Checksum = ChecksumHelper.CalculateChecksum(request.P1.Command, reqData, true);
                }

                string jsonToSend = JsonSerializer.Serialize(request, new JsonSerializerOptions { WriteIndented = true });
                txtPreviewJson.Text = jsonToSend; 

                string compactJson = JsonSerializer.Serialize(request);
                await dataWriter.WriteAsync(compactJson);

                _ = dbService.SaveRequestAsync(txnId, commandCode, compactJson);

                Log($"📤 Sent Request ({commandCode}):\n{compactJson}");
            }
            catch (Exception ex)
            {
                Log($"❌ Failed to send request: {ex.Message}");
            }
        }

        private string currentCommandTag = "020000";

        private async void SendCustomJson_Click(object sender, RoutedEventArgs e)
        {
            if (!isConnected || dataWriter == null)
            {
                Log("⚠ Bluetooth not connected.");
                return;
            }

            string json = txtPreviewJson.Text ?? "".Trim();
            if (string.IsNullOrWhiteSpace(json)) return;

            try
            {
                string jsonToSend = json;
                try 
                {
                    var doc = JsonDocument.Parse(json);
                    jsonToSend = JsonSerializer.Serialize(doc.RootElement);
                }
                catch
                {
                    Log("⚠ Warning: Invalid JSON format detected. Sending as raw text.");
                }

                await dataWriter.WriteAsync(jsonToSend);

                Log($"📤 Sent Custom Data:\n{jsonToSend}");
            }
            catch (Exception ex)
            {
                Log($"❌ Failed to send custom data: {ex.Message}");
            }
        }

        private void Log(string message)
        {
            Dispatcher.UIThread.InvokeAsync(() =>
            {
                try
                {
                    string logMessage = $"[{DateTime.Now:HH:mm:ss}] {message}\n";
                    if (txtReceivedData != null) 
                    {
                        txtReceivedData.Text += logMessage;
                        txtReceivedData.CaretIndex = txtReceivedData.Text.Length;
                    }

                    string logFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs", "bluetooth_log.txt");
                    Directory.CreateDirectory(Path.GetDirectoryName(logFile) ?? "");
                    File.AppendAllText(logFile, logMessage);
                }
                catch { }
            });
        }


        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            if (txtReceivedData != null) txtReceivedData.Text = string.Empty;
        }

        private async void Copy_Click(object sender, RoutedEventArgs e)
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard != null && txtReceivedData != null) 
            {
                await clipboard.SetTextAsync(txtReceivedData.Text ?? string.Empty);
                Log("Copied to clipboard.");
            }
        }

        private async void Scan_Click(object sender, RoutedEventArgs e)
        {
            await ScanForDevices();
        }

        private void lstDevices_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (lstDevices.SelectedIndex >= 0 && lstDevices.SelectedIndex < discoveredDevices.Count)
            {
                var selectedDevice = discoveredDevices[lstDevices.SelectedIndex];
                string macAddress = selectedDevice.DeviceAddress.ToString("C");
                txtDeviceAddress.Text = macAddress;
                Log($"✅ Selected device: {selectedDevice.DeviceName} ({macAddress})");
            }
        }

        private async void lstDevices_DoubleTapped(object sender, Avalonia.Input.TappedEventArgs e)
        {
            if (lstDevices.SelectedIndex >= 0)
            {
                 lstDevices_SelectionChanged(lstDevices, new SelectionChangedEventArgs(e.RoutedEvent, new List<object>(), new List<object>()));
                 await ConnectToDevice();
            }
        }

        private async Task ScanForDevices()
        {
            try
            {
                Log("🔍 Scanning for Bluetooth devices (Paired)...");

                discoveredDevices.Clear();
                lstDevices.ItemsSource = null;

                var devices = await Task.Run(() => 
                {
                    var client = new BluetoothClient();
                    return client.PairedDevices;
                });

                Log($"ℹ Found {devices.Count()} paired device(s).");
                var items = new List<string>();

                foreach (var deviceInfo in devices)
                {
                    try
                    {
                        discoveredDevices.Add(deviceInfo);
                        string macAddress = deviceInfo.DeviceAddress.ToString("C");
                        string displayInfo = $"{deviceInfo.DeviceName} ({macAddress})";
                        items.Add(displayInfo);
                    }
                    catch (Exception ex)
                    {
                         Log($"⚠ Error retrieving device info: {ex.Message}");
                    }
                }

                lstDevices.ItemsSource = items;

                if (discoveredDevices.Count == 0)
                {
                    Log("⚠ No paired Bluetooth devices found.");
                }
            }
            catch (Exception ex)
            {
                Log($"❌ Failed to scan: {ex.Message}");
            }
        }

        private void DisconnectFromDevice()
        {
            try
            {
                if (dataWriter != null)
                {
                    dataWriter.Dispose();
                }
            }
            catch { }
            dataWriter = null;

            try
            {
                if (dataReader != null)
                {
                    dataReader.Dispose();
                }
            }
            catch { }
            dataReader = null;

            try
            {
                if (networkStream != null)
                {
                    networkStream.Dispose();
                }
            }
            catch { }
            networkStream = null;

#if WINDOWS
            try
            {
                if (uwpSocket != null)
                {
                    uwpSocket.Dispose();
                }
            }
            catch { }
            uwpSocket = null;
#endif

            try
            {
                if (bluetoothClient != null)
                {
                    bluetoothClient.Dispose();
                }
            }
            catch { }
            bluetoothClient = null;

            isConnected = false;

            Dispatcher.UIThread.InvokeAsync(() =>
            {
                UpdateConnectionStatus(false);
                Log("❌ Disconnected.");
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            DisconnectFromDevice();
            if (serialPort != null && serialPort.IsOpen)
            {
                serialPort.Close();
            }
            base.OnClosed(e);
        }

        // ==========================================
        // USB SERIAL COMMUNICATION LOGIC
        // ==========================================
        private void RefreshPorts_Click(object sender, RoutedEventArgs e)
        {
            comboPorts.ItemsSource = SerialPort.GetPortNames();
            if (comboPorts.ItemCount > 0)
                comboPorts.SelectedIndex = 0;
        }

        private void ConnectSerial_Click(object sender, RoutedEventArgs e)
        {
            if (serialPort == null || !serialPort.IsOpen)
            {
                try
                {
                    if (comboPorts.SelectedItem == null || comboBaud.SelectedItem == null)
                    {
                        Log("⚠ Please select a COM port and Baud Rate.");
                        return;
                    }

                    string portName = comboPorts.SelectedItem.ToString() ?? "";
                    string baudStr = ((ComboBoxItem)comboBaud.SelectedItem).Content?.ToString() ?? "115200";
                    
                    serialPort = new SerialPort();
                    serialPort.PortName = portName;
                    serialPort.BaudRate = int.Parse(baudStr);
                    serialPort.DataReceived += SerialPort_DataReceived;
                    serialPort.Open();
                    
                    Log($"🔌 USB Serial connected to {portName} at {baudStr} baud.");
                    
                    btnConnectSerial.IsVisible = false;
                    btnDisconnectSerial.IsVisible = true;
                    
                    txtConnectionStatus.Text = $"• Connected ({portName})";
                    txtConnectionStatus.Foreground = new SolidColorBrush(Color.Parse("#A6E22E"));
                    
                    var serialIcon = this.FindControl<Avalonia.Controls.Shapes.Ellipse>("serialIcon");
                    if (serialIcon != null) serialIcon.Fill = new SolidColorBrush(Color.Parse("#A6E22E"));
                }
                catch (Exception ex)
                {
                    Log("⚠ Failed to open USB port: " + ex.Message);
                }
            }
        }

        private void DisconnectSerial_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (serialPort != null && serialPort.IsOpen)
                {
                    serialPort.Close();
                }
            }
            catch (Exception ex)
            {
                Log($"⚠ Error closing port: {ex.Message}");
            }

            Log("❌ USB Serial port disconnected.");
            btnConnectSerial.IsVisible = true;
            btnDisconnectSerial.IsVisible = false;
            
            txtConnectionStatus.Text = "• Not Connected";
            txtConnectionStatus.Foreground = new SolidColorBrush(Color.Parse("#D63031"));
            var serialIcon = this.FindControl<Avalonia.Controls.Shapes.Ellipse>("serialIcon");
            if (serialIcon != null) serialIcon.Fill = new SolidColorBrush(Color.Parse("#D63031"));
        }

        private void SerialPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try 
            {
                string data = serialPort.ReadExisting();
                Dispatcher.UIThread.Post(() =>
                {
                    Log("📥 USB Received:\n" + data);
                    try
                    {
                        var json = JsonSerializer.Deserialize<JsonElement>(data);
                        if (json.TryGetProperty("checksum", out JsonElement checksumElem) && 
                            json.TryGetProperty("body", out JsonElement bodyElem) && 
                            json.TryGetProperty("command", out JsonElement cmdElem))
                        {
                            string checksum = checksumElem.GetString() ?? "";
                            string body = bodyElem.ToString();
                            string cmd = cmdElem.GetString() ?? "";
                            string key = txtUsbKey.Text ?? "";
                            string hash = GenerateHmacSha256(key, body);
                            
                            if (checksum == hash)
                                Log("✅ Response HMAC checksum valid.");
                            else
                                Log("❌ Invalid HMAC checksum.");
                        }
                    }
                    catch
                    {
                        // Not valid wrapper format
                    }
                });
            }
            catch { }
        }

        private void NavUsb_Click(object sender, RoutedEventArgs e)
        {
            if (sender is RadioButton rb && rb.Tag != null)
            {
                txtCurrentCommand.Text = rb.Content?.ToString() ?? "Unknown Command";
                string cmd = rb.Tag.ToString() ?? "";
                
                pnlUsbAccid.IsVisible = false;
                pnlUsbAmount.IsVisible = cmd.Contains("Money") || cmd.Contains("Purchase") || cmd.Contains("settlement");
                pnlUsbArea.IsVisible = cmd.Contains("offlinePurchaseUpdate") || cmd.Contains("updateService");
                pnlUsbServiceId.IsVisible = cmd.Contains("updateService") || cmd.Contains("createService") || cmd.Contains("Purchase");
                pnlUsbEnquiryTxn.IsVisible = cmd == "statusCheck";
                pnlUsbCardTok.IsVisible = cmd.Contains("Money") || cmd.Contains("createService") || cmd.Contains("updateService") || cmd.Contains("Purchase");
                pnlUsbFundingSource.IsVisible = cmd.Contains("addMoney");
                pnlUsbTxnSubTypeId.IsVisible = cmd.Contains("addMoney");
                pnlUsbTxnSubTypeDesc.IsVisible = cmd.Contains("addMoney");
                pnlUsbReconcileData.IsVisible = cmd.Contains("recon");

                if (cmd == "settlement") txtUsbAmount.Text = "000000000000";
            }
        }

        private void SendUsbRequest_Click(object sender, RoutedEventArgs e)
        {
            if (serialPort == null || !serialPort.IsOpen)
            {
                Log("⚠ USB Serial port not connected.");
                return;
            }

            string cmd = "addMoney"; // Default fallback
            foreach (var child in pnlNavUsb.Children)
            {
                if (child is RadioButton rb && rb.IsChecked == true)
                {
                    cmd = rb.Tag?.ToString() ?? "";
                    break;
                }
            }

            string key = txtUsbKey.Text?.Trim() ?? "";
            string bodyJson = CreateUsbBodyJson(cmd);
            string hash = GenerateHmacSha256(key, bodyJson);

            var payload = new
            {
                command = cmd,
                checksum = hash,
                body = JsonSerializer.Deserialize<object>(bodyJson)
            };

            string json = JsonSerializer.Serialize(payload);
            
            try
            {
                serialPort.WriteLine(json);
                Log("📤 USB Sent:\n" + json);
            }
            catch (Exception ex)
            {
                Log("⚠ Failed to send over USB: " + ex.Message);
            }
        }

        private string GenerateHmacSha256(string key, string message)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(key));
            var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(message));
            return Convert.ToBase64String(hashBytes);
        }

        private string CreateUsbBodyJson(string command)
        {
            string txnSrNo = string.IsNullOrWhiteSpace(txtUsbAccid.Text)
                ? new Random().Next(100000, 999999).ToString()
                : txtUsbAccid.Text.Trim();

            string date = DateTime.Now.ToString("ddMMyyyy");
            string time = DateTime.Now.ToString("HHmmss");

            var baseBody = new
            {
                date,
                time,
                txnSrNo,
                afcDeviceId = "PSM61927",
                shiftId = "797",
                stnCode = "456",
                zoneCode = "123"
            };

            object body = command switch
            {
                "addMoney" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.afcDeviceId,
                    amount = txtUsbAmount.Text?.Trim(),
                    baseBody.shiftId,
                    cardTokenNumber = string.IsNullOrWhiteSpace(txtUsbCardTok.Text) ? "bbfbf393f330994323f3490e112087ef42be42c99585dd9b8e60dd9beb07e8b7" : txtUsbCardTok.Text.Trim(),
                    baseBody.stnCode,
                    baseBody.zoneCode,
                    transactionSubType = new
                    {
                        txnSubTypeId = string.IsNullOrWhiteSpace(txtUsbTxnSubTypeId.Text) ? "null" : txtUsbTxnSubTypeId.Text.Trim(),
                        txnSubTypeDesc = string.IsNullOrWhiteSpace(txtUsbTxnSubTypeDesc.Text) ? "null" : txtUsbTxnSubTypeDesc.Text.Trim(),
                        fundingSource = string.IsNullOrWhiteSpace(txtUsbFundingSource.Text) ? "02" : txtUsbFundingSource.Text.Trim(),
                        extTerminalId = "null"
                    }
                },
                "balanceSync" => baseBody,
                "readService" => baseBody,
                "createService" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.afcDeviceId,
                    baseBody.shiftId,
                    baseBody.stnCode,
                    baseBody.zoneCode,
                    serviceId = txtUsbServiceId.Text?.Trim(),
                    cardTokenNumber = string.IsNullOrWhiteSpace(txtUsbCardTok.Text) ? "bbfbf393f330994323f3490e112087ef42be42c99585dd9b8e60dd9beb07e8b7" : txtUsbCardTok.Text.Trim(),
                },
                "updateService" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.afcDeviceId,
                    baseBody.shiftId,
                    baseBody.stnCode,
                    baseBody.zoneCode,
                    cardTokenNumber = string.IsNullOrWhiteSpace(txtUsbCardTok.Text) ? "bbfbf393f330994323f3490e112087ef42be42c99585dd9b8e60dd9beb07e8b7" : txtUsbCardTok.Text.Trim(),
                    serviceData = txtUsbArea.Text?.Trim(),
                    serviceId = txtUsbServiceId.Text?.Trim()
                },
                "offlinePurchase" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.afcDeviceId,
                    amount = txtUsbAmount.Text?.Trim(),
                    baseBody.shiftId,
                    cardTokenNumber = string.IsNullOrWhiteSpace(txtUsbCardTok.Text) ? "bbfbf393f330994323f3490e112087ef42be42c99585dd9b8e60dd9beb07e8b7" : txtUsbCardTok.Text.Trim(),
                    serviceId = txtUsbServiceId.Text?.Trim(),
                    baseBody.stnCode,
                    baseBody.zoneCode
                },
                "offlinePurchaseUpdate" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.afcDeviceId,
                    amount = txtUsbAmount.Text?.Trim(),
                    baseBody.shiftId,
                    cardTokenNumber = string.IsNullOrWhiteSpace(txtUsbCardTok.Text) ? "bbfbf393f330994323f3490e112087ef42be42c99585dd9b8e60dd9beb07e8b7" : txtUsbCardTok.Text.Trim(),
                    serviceId = txtUsbServiceId.Text?.Trim(),
                    serviceData = txtUsbArea.Text?.Trim(),
                    baseBody.stnCode,
                    baseBody.zoneCode
                },
                "settlement" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.afcDeviceId,
                    amount = "000000000000",
                    baseBody.shiftId,
                    baseBody.stnCode,
                    baseBody.zoneCode
                },
                "statusCheck" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.afcDeviceId,
                    enquiryTxn = txtUsbEnquiryTxn.Text?.Trim(),
                    baseBody.shiftId,
                    baseBody.stnCode,
                    baseBody.zoneCode
                },
                "healthCheck" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.stnCode,
                    baseBody.zoneCode
                },
                "recon" => new
                {
                    baseBody.date,
                    baseBody.time,
                    baseBody.txnSrNo,
                    baseBody.afcDeviceId,
                    baseBody.shiftId,
                    baseBody.stnCode,
                    baseBody.zoneCode,
                    reconcileData = new
                    {
                        positiveCount = string.IsNullOrWhiteSpace(txtUsbPositiveCount.Text) ? "0000" : txtUsbPositiveCount.Text.Trim(),
                        positiveTotal = string.IsNullOrWhiteSpace(txtUsbPositiveTotal.Text) ? "0000" : txtUsbPositiveTotal.Text.Trim(),
                        topUpPositiveCount = string.IsNullOrWhiteSpace(txtUsbTopUpPositiveCount.Text) ? "0000" : txtUsbTopUpPositiveCount.Text.Trim(),
                        topUpPositiveTotal = string.IsNullOrWhiteSpace(txtUsbTopUpPositiveTotal.Text) ? "0000" : txtUsbTopUpPositiveTotal.Text.Trim()
                    }
                },
                _ => baseBody
            };

            return JsonSerializer.Serialize(body);
        }

        private async void ViewDatabase_Click(object sender, RoutedEventArgs e)
        {
            overlayDatabase.IsVisible = true;
            await LoadDatabaseRecords();
        }

        private void CloseDatabase_Click(object sender, RoutedEventArgs e)
        {
            overlayDatabase.IsVisible = false;
        }

        private async void RefreshDb_Click(object sender, RoutedEventArgs e)
        {
            await LoadDatabaseRecords();
        }

        private async Task LoadDatabaseRecords()
        {
            try
            {
                var records = await dbService.GetTransactionsAsync();
                var dg = this.FindControl<Avalonia.Controls.DataGrid>("dgTransactions");
                if (dg != null)
                {
                    dg.ItemsSource = records;
                }
            }
            catch (Exception ex)
            {
                Log($"⚠ Failed to load database: {ex.Message}");
            }
        }
    }
    
    public static class EdcCommands
    {
        public const string OFFLINE_PURCHASE_COMMAND = "022000";
        public const string PIN_SET_MONEY_UPDATE_COMMAND = "020071";
        public const string CREATE_SERVICE_COMMAND = "020083";
        public const string MONEY_ADD_COMMAND = "020028";
        public const string BALANCE_SYNC_COMMAND = "020029";
        public const string ONLINE_BALANCE_ENQUIRY_COMMAND = "012031";
        public const string SERVICE_READ_COMMAND = "PC0003";
        public const string STATUS_CHECK_COMMAND = "PC0001";
        public const string SETTLEMENT_COMMAND = "020092";
        public const string BULK_STATUS_COMMAND = "PC0009";
        public const string TXN_CANCELLED_COMMAND = "PC0007";
        public const string UPDATE_AREA_OFFLINE_COMMAND = "PC0002";
        public const string BLOCK_SERVICE_COMMAND = "PC0005";
        public const string RECONCILE_COMMAND = "PC0006";
    }

    public class BaseMessage
    {
        [JsonPropertyName("h1")]
        public string Checksum { get; set; } = "";

        [JsonPropertyName("p1")]
        public PayloadContent P1 { get; set; } = new PayloadContent();
    }

    public class PayloadContent
    {
        [JsonPropertyName("c1")]
        public string Command { get; set; } = "";

        [JsonPropertyName("i1")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public InputData? RequestData { get; set; }

        [JsonPropertyName("o1")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ResponseData? ResponseData { get; set; }
    }

    public class InputData
    {
        [JsonPropertyName("d1")] public string Date { get; set; } = "";
        [JsonPropertyName("d2")] public string Time { get; set; } = "";
        [JsonPropertyName("d3")] public string TxnSrNo { get; set; } = "";
        [JsonPropertyName("d4")] public string DeviceId { get; set; } = "";
        [JsonPropertyName("d5")] public string Amount { get; set; } = "0"; 
        [JsonPropertyName("d6")] public string ServiceData { get; set; } = "null";
        [JsonPropertyName("d7")] public string Handshake { get; set; } = "null";
        [JsonPropertyName("d8")] public string TransactionSubType { get; set; } = "null";
        [JsonPropertyName("d9")] public string EnquiryTxn { get; set; } = "null";
        [JsonPropertyName("d10")] public string ServiceId { get; set; } = "null";
        [JsonPropertyName("d11")] public string RRN { get; set; } = "null";
        [JsonPropertyName("d12")] public string ReconcileData { get; set; } = "null";
        [JsonPropertyName("d13")] public string AccountingID { get; set; } = "null";
        [JsonPropertyName("d14")] public string ShiftID { get; set; } = "null";
        [JsonPropertyName("d15")] public string CardTokenNumber { get; set; } = "null";
        [JsonPropertyName("d16")] public string CardScheme { get; set; } = "null";
        [JsonPropertyName("d17")] public string BulkStatus { get; set; } = "null";
        [JsonPropertyName("d18")] public string ParentDeviceTypeId { get; set; } = "1";
    }

    public class ResponseData
    {
        [JsonPropertyName("r1")] public string TransactionSrNo { get; set; } = "";
        [JsonPropertyName("r2")] public StatusWrapper? ResponseCode { get; set; }
        [JsonPropertyName("r3")] public string ApprovarCode { get; set; } = "null";
        [JsonPropertyName("r4")] public string RRN { get; set; } = "null";
        [JsonPropertyName("r5")] public string Stan { get; set; } = "null";
        [JsonPropertyName("r6")] public string Tid { get; set; } = "null";
        [JsonPropertyName("r7")] public string Mid { get; set; } = "null";
        [JsonPropertyName("r8")] public string BatchNo { get; set; } = "null";
        [JsonPropertyName("r9")] public string PanToken { get; set; } = "null";
        [JsonPropertyName("r10")] public string ChipBalance { get; set; } = "null";
        [JsonPropertyName("r11")] public string TotalBalance { get; set; } = "null";
        [JsonPropertyName("r12")] public string LastCardNumber { get; set; } = "null";
        [JsonPropertyName("r13")] public string ScanData { get; set; } = "null";
        [JsonPropertyName("r14")] public string ServiceData { get; set; } = "null";
        [JsonPropertyName("r16")] public string SettlementData { get; set; } = "null";
        [JsonPropertyName("r17")] public string EnquiryTxn { get; set; } = "null";
        [JsonPropertyName("r18")] public string AffectiveDate { get; set; } = "null";
        [JsonPropertyName("r19")] public string ServiceId { get; set; } = "null";
        [JsonPropertyName("r20")] public string CardScheme { get; set; } = "null";
        [JsonPropertyName("r21")] public string SyncBalance { get; set; } = "null";
        [JsonPropertyName("r22")] public string CardBin { get; set; } = "null";
        [JsonPropertyName("r25")] public string BulkStatusString { get; set; } = "null";
    }

    public class StatusWrapper
    {
        [JsonPropertyName("response")]
        public string Response { get; set; } = "";

        [JsonPropertyName("status")]
        public StatusObj? Status { get; set; }
    }

    public class StatusObj
    {
        [JsonPropertyName("code")] public string Code { get; set; } = "";
        [JsonPropertyName("desc")] public string Desc { get; set; } = "";
        [JsonPropertyName("message")] public string Message { get; set; } = "";
    }

    public static class ChecksumHelper
    {
        public static string CalculateChecksum(string command, object dataObject, bool isRequest)
        {
            try 
            {
                var dict = new System.Collections.Generic.Dictionary<string, object>();
                dict["c1"] = command;
                
                if (isRequest)
                {
                    string innerJson = JsonSerializer.Serialize(dataObject);
                    dict["i1"] = innerJson;
                }
                else
                {
                    dict["o1"] = dataObject;
                }

                string jsonString = JsonSerializer.Serialize(dict);
                
                using (SHA256 sha256 = SHA256.Create())
                {
                    byte[] bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(jsonString));
                    return BitConverter.ToString(bytes).Replace("-", "").ToUpper();
                }
            }
            catch
            {
                return "";
            }
        }
    }

    public class DatabaseService
    {
        public Task InitializeAsync() => Task.CompletedTask;
        public Task SaveRequestAsync(string txnId, string cmd, string json) => Task.CompletedTask;
        public Task SaveResponseAsync(string txnId, string json, string status) => Task.CompletedTask;
        public Task<List<TransactionRecord>> GetTransactionsAsync() => Task.FromResult(new List<TransactionRecord>());
    }

    public class TransactionRecord
    {
        public int Id { get; set; }
        public string RequestTime { get; set; } = "";
        public string TxnRef { get; set; } = "";
        public string Command { get; set; } = "";
        public string Status { get; set; } = "";
        public string RequestJson { get; set; } = "";
        public string ResponseJson { get; set; } = "";
    }
}