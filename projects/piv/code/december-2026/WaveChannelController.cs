using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace WaveChannelController
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private readonly ComboBox portCombo = new ComboBox();
        private readonly NumericUpDown baudBox = new NumericUpDown();
        private readonly CheckBox binaryTelemetryCheckBox = new CheckBox();
        private readonly Button refreshButton = new Button();
        private readonly Button connectButton = new Button();
        private readonly Button startButton = new Button();
        private readonly Button stopButton = new Button();
        private readonly Button zeroButton = new Button();
        private readonly Button applyConfigButton = new Button();
        private readonly Button simulateButton = new Button();
        private readonly Button videoOnlyButton = new Button();
        private readonly Button videoTrackerButton = new Button();
        private readonly Button videoPivButton = new Button();

        private readonly TextBox experimentNameTextBox = new TextBox();
        private readonly TextBox adbPathTextBox = new TextBox();
        private readonly TextBox focusTapTextBox = new TextBox();
        private readonly TextBox swipeTextBox = new TextBox();
        private readonly TextBox recordTapTextBox = new TextBox();
        private readonly TextBox videoSecondsTextBox = new TextBox();
        private readonly TextBox pivFpsTextBox = new TextBox();
        private readonly TextBox pivPixelsPerMeterTextBox = new TextBox();
        private readonly TextBox pivRoiTextBox = new TextBox();
        private readonly TextBox pivWindowSizeTextBox = new TextBox();
        private readonly TextBox pivOverlapTextBox = new TextBox();
        private readonly TextBox pivSearchRadiusTextBox = new TextBox();
        private readonly TextBox pivFrameStepTextBox = new TextBox();
        private readonly TextBox pivSig2NoiseTextBox = new TextBox();
        private readonly TextBox pivMedianThresholdTextBox = new TextBox();
        private readonly TextBox waterDepthTextBox = new TextBox();
        private readonly TextBox kTextBox = new TextBox();
        private readonly TextBox irefTextBox = new TextBox();
        private readonly TextBox voltageTextBox = new TextBox();
        private readonly TextBox startDelayMsTextBox = new TextBox();
        private readonly TextBox forwardMsTextBox = new TextBox();
        private readonly TextBox pauseMsTextBox = new TextBox();
        private readonly TextBox sampleHzTextBox = new TextBox();
        private readonly TextBox returnSpeedTextBox = new TextBox();
        private readonly TextBox toleranceTextBox = new TextBox();
        private readonly TextBox filterAlphaTextBox = new TextBox();
        private readonly TextBox velocityAlphaTextBox = new TextBox();
        private readonly TextBox pidKpTextBox = new TextBox();
        private readonly TextBox pidKiTextBox = new TextBox();
        private readonly TextBox pidKdTextBox = new TextBox();

        private readonly TextBox logTextBox = new TextBox();
        private readonly Label statusLabel = new Label();

        private readonly MetricTile angleTile = new MetricTile("Angulo", "deg");
        private readonly MetricTile speedTile = new MetricTile("Vel lineal", "cm/s");
        private readonly MetricTile rpmTile = new MetricTile("RPM", "rpm");
        private readonly MetricTile maxLinearTile = new MetricTile("Vel media avance", "cm/s");
        private readonly MetricTile currentTile = new MetricTile("Corriente", "A");
        private readonly MetricTile torqueTile = new MetricTile("Torque", "N*m");
        private readonly MetricTile mechPowerTile = new MetricTile("P mecanica", "W");
        private readonly MetricTile elecPowerTile = new MetricTile("P electrica", "W");
        private readonly MetricTile mechEnergyTile = new MetricTile("E mecanica", "J");
        private readonly MetricTile elecEnergyTile = new MetricTile("E electrica", "J");
        private readonly MetricTile efficiencyTile = new MetricTile("Eficiencia", "%");
        private readonly MetricTile effectiveVoltageTile = new MetricTile("V efectivo", "V");
        private readonly PlotPanel plotPanel = new PlotPanel();

        private readonly StringBuilder serialBuffer = new StringBuilder();
        private readonly List<byte> serialBytes = new List<byte>();
        private int serialByteStartIndex;
        private readonly Timer connectProbeTimer = new Timer();
        private readonly Timer simulationTimer = new Timer();
        private readonly List<DataSample> runSamples = new List<DataSample>();
        private readonly object serialSync = new object();
        private readonly object serialWriteSync = new object();
        private readonly object dataWriterSync = new object();

        private SerialPort serialPort;
        private StreamWriter dataWriter;
        private string currentDataFilePath;
        private RunSettings currentRunSettings;
        private bool dataRunStarted;
        private bool waitingForStartResponse;
        private double observedForwardMeanVelocityMps;
        private bool isSimulating;
        private bool videoPivWorkflowActive;
        private int simulationTickCount;
        private double simulationMechanicalEnergyJ;
        private double simulationElectricalEnergyJ;
        private double simulationForwardMeanVelocityMps;
        private bool appCurrentInitialized;
        private bool appVelocityInitialized;
        private double appFilteredCurrentA;
        private double appFilteredLinearVelocityMps;
        private double appMechanicalEnergyJ;
        private double appElectricalEnergyJ;
        private double appForwardMeanLinearVelocityMps;
        private bool appForwardTracking;
        private long appForwardStartPositionCounts;
        private long appForwardLastPositionCounts;
        private double lastRawElapsedUs = double.NaN;
        private double runElapsedOriginUs = double.NaN;
        private long lastRawPositionCounts;
        private int lastSampleIndex = -1;
        private double acs712ZeroVoltage = 2.5;
        private DateTime lastVisualUpdateUtc = DateTime.MinValue;
        private DateTime runStartUtc = DateTime.MinValue;
        private int logLineCount;

        private const double PulleyDiameterM = 0.0255;
        private const double PulleyRadiusM = PulleyDiameterM / 2.0;
        private const double CmPerMeter = 100.0;
        private const double VisualTelemetryIntervalMs = 1000.0 / 15.0;
        private const double EncoderCountsPerRev = 4096.0;
        private const double TwoPi = Math.PI * 2.0;
        private const double AdcReferenceVoltage = 5.0;
        private const double AdcMaxCounts = 1023.0;
        private const double Acs712SensitivityVPerA = 0.185;
        private const double NominalSupplyVoltageV = 12.0;
        private const double MaxReasonableLinearVelocityMps = 2.0;
        private const double MinVelocityDtSeconds = 0.0005;
        private const byte BinaryHeader0 = 0xAA;
        private const byte BinaryHeader1 = 0x55;
        private const int BinaryPacketSize = 22;
        private const int LegacyBinaryPacketSize = 19;
        private const int SerialParserMaxBufferedBytes = 512;
        private const int SerialParserCompactThresholdBytes = 1024;
        private const int MaxLogLines = 600;

        public MainForm()
        {
            Text = "Control canal de olas";
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.FromArgb(245, 247, 250);
            MinimumSize = new Size(1280, 820);
            Size = new Size(1420, 900);
            StartPosition = FormStartPosition.CenterScreen;

            BuildLayout();
            RefreshPorts();
            LoadUiSettings();
            SetConnectedState(false);

            connectProbeTimer.Interval = 1600;
            connectProbeTimer.Tick += (sender, args) =>
            {
                connectProbeTimer.Stop();
                SendCommand("GETCFG");
            };

            simulationTimer.Interval = 50;
            simulationTimer.Tick += (sender, args) => SimulationTick();

            FormClosing += (sender, args) =>
            {
                SaveUiSettings();
                simulationTimer.Stop();
                CloseDataFile("app cerrada");
                CloseSerial();
            };
        }

        private void BuildLayout()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 5,
                Padding = new Padding(12),
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 260));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 220));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 135));
            Controls.Add(root);

            var topPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
            };
            topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 68F));
            topPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 32F));
            root.Controls.Add(topPanel, 0, 0);

            var canalGroup = new GroupBox
            {
                Dock = DockStyle.Fill,
                Text = "Canal y telemetria",
                ForeColor = Color.FromArgb(44, 58, 72),
                Padding = new Padding(8, 10, 8, 8),
            };

            var pivGroup = new GroupBox
            {
                Dock = DockStyle.Fill,
                Text = "Camara y PIV directo multipasada",
                ForeColor = Color.FromArgb(44, 58, 72),
                Padding = new Padding(8, 10, 8, 8),
            };
            topPanel.Controls.Add(canalGroup, 0, 0);
            topPanel.Controls.Add(pivGroup, 1, 0);

            var toolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, 4, 0, 0),
            };
            canalGroup.Controls.Add(toolbar);

            var pivToolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(0, 4, 0, 0),
            };
            pivGroup.Controls.Add(pivToolbar);

            portCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            portCombo.Width = 90;
            baudBox.Minimum = 9600;
            baudBox.Maximum = 1000000;
            baudBox.Value = 500000;
            baudBox.Increment = 9600;
            baudBox.Width = 88;
            binaryTelemetryCheckBox.Text = "Binario";
            binaryTelemetryCheckBox.Checked = true;
            binaryTelemetryCheckBox.AutoSize = true;
            binaryTelemetryCheckBox.Margin = new Padding(8, 8, 4, 0);

            ConfigureButton(refreshButton, "Actualizar", 86);
            ConfigureButton(connectButton, "Conectar", 88);
            ConfigureButton(startButton, "Accionar canal", 108);
            ConfigureButton(stopButton, "Stop", 70);
            ConfigureButton(zeroButton, "Cero", 70);
            ConfigureButton(applyConfigButton, "Aplicar parametros", 136);
            ConfigureButton(simulateButton, "Simular ensayo", 112);
            ConfigureButton(videoOnlyButton, "Canal + video", 118);
            ConfigureButton(videoTrackerButton, "Canal + video/Tracker", 158);
            ConfigureButton(videoPivButton, "Canal + video/PIV", 136);

            startButton.BackColor = Color.FromArgb(29, 126, 88);
            startButton.ForeColor = Color.White;
            videoOnlyButton.BackColor = Color.FromArgb(41, 128, 117);
            videoOnlyButton.ForeColor = Color.White;
            videoTrackerButton.BackColor = Color.FromArgb(44, 116, 96);
            videoTrackerButton.ForeColor = Color.White;
            videoPivButton.BackColor = Color.FromArgb(35, 96, 164);
            videoPivButton.ForeColor = Color.White;
            stopButton.BackColor = Color.FromArgb(178, 55, 55);
            stopButton.ForeColor = Color.White;

            SetTextBox(experimentNameTextBox, "ensayo_olas", 150);
            SetTextBox(adbPathTextBox, "C:\\platform-tools\\adb.exe", 170);
            SetTextBox(focusTapTextBox, "1150,550", 78);
            SetTextBox(swipeTextBox, "1150,710,1050,710", 126);
            SetTextBox(recordTapTextBox, "1950,500", 78);
            SetTextBox(videoSecondsTextBox, "3", 42);
            SetTextBox(pivFpsTextBox, "240", 46);
            SetTextBox(pivPixelsPerMeterTextBox, "3750", 58);
            SetTextBox(pivRoiTextBox, "200,0,880,720", 126);
            SetTextBox(pivWindowSizeTextBox, "32", 42);
            SetTextBox(pivOverlapTextBox, "20", 42);
            SetTextBox(pivSearchRadiusTextBox, "5", 42);
            SetTextBox(pivFrameStepTextBox, "1", 36);
            SetTextBox(pivSig2NoiseTextBox, "0.18", 42);
            SetTextBox(pivMedianThresholdTextBox, "8.0", 42);
            SetTextBox(waterDepthTextBox, "0.04", 70);
            SetTextBox(kTextBox, "0.385", 64);
            SetTextBox(irefTextBox, "0.17", 64);
            SetTextBox(voltageTextBox, "12.0", 64);
            SetTextBox(startDelayMsTextBox, "1000", 64);
            SetTextBox(forwardMsTextBox, "880", 64);
            SetTextBox(pauseMsTextBox, "200", 64);
            SetTextBox(sampleHzTextBox, "100", 58);
            SetTextBox(returnSpeedTextBox, "0.05", 64);
            SetTextBox(toleranceTextBox, "0.90", 64);
            SetTextBox(filterAlphaTextBox, "0.25", 64);
            SetTextBox(velocityAlphaTextBox, "0.65", 58);
            SetTextBox(pidKpTextBox, "500", 64);
            SetTextBox(pidKiTextBox, "500", 64);
            SetTextBox(pidKdTextBox, "5", 64);

            AddField(toolbar, "Puerto", portCombo);
            toolbar.Controls.Add(refreshButton);
            AddField(toolbar, "Baud", baudBox);
            toolbar.Controls.Add(binaryTelemetryCheckBox);
            toolbar.Controls.Add(connectButton);
            toolbar.Controls.Add(startButton);
            toolbar.Controls.Add(stopButton);
            toolbar.Controls.Add(zeroButton);
            toolbar.Controls.Add(applyConfigButton);
            toolbar.Controls.Add(simulateButton);
            AddField(toolbar, "Ensayo", experimentNameTextBox);
            AddField(toolbar, "Profundidad agua", waterDepthTextBox);
            AddField(toolbar, "K motor", kTextBox);
            AddField(toolbar, "Iref", irefTextBox);
            AddField(toolbar, "Voltaje avance", voltageTextBox);
            AddField(toolbar, "Delay inicio ms", startDelayMsTextBox);
            AddField(toolbar, "Avance ms", forwardMsTextBox);
            AddField(toolbar, "Pausa retorno ms", pauseMsTextBox);
            AddField(toolbar, "Frecuencia muestreo Hz", sampleHzTextBox);
            AddField(toolbar, "Vel retorno m/s", returnSpeedTextBox);
            AddField(toolbar, "Tol cero deg", toleranceTextBox);
            AddField(toolbar, "Filtro alpha", filterAlphaTextBox);
            AddField(toolbar, "Filtro vel", velocityAlphaTextBox);
            AddField(toolbar, "PID Kp", pidKpTextBox);
            AddField(toolbar, "PID Ki", pidKiTextBox);
            AddField(toolbar, "PID Kd", pidKdTextBox);

            pivToolbar.Controls.Add(videoOnlyButton);
            pivToolbar.Controls.Add(videoTrackerButton);
            pivToolbar.Controls.Add(videoPivButton);
            AddField(pivToolbar, "ADB", adbPathTextBox);
            AddField(pivToolbar, "Enfoque", focusTapTextBox);
            AddField(pivToolbar, "Deslizar", swipeTextBox);
            AddField(pivToolbar, "Grabar", recordTapTextBox);
            AddField(pivToolbar, "Video s", videoSecondsTextBox);
            AddField(pivToolbar, "PIV fps", pivFpsTextBox);
            AddField(pivToolbar, "px/m", pivPixelsPerMeterTextBox);
            AddField(pivToolbar, "ROI x,y,w,h", pivRoiTextBox);
            AddField(pivToolbar, "Win", pivWindowSizeTextBox);
            AddField(pivToolbar, "Overlap", pivOverlapTextBox);
            AddField(pivToolbar, "Search", pivSearchRadiusTextBox);
            AddField(pivToolbar, "Delta", pivFrameStepTextBox);
            AddField(pivToolbar, "Corr", pivSig2NoiseTextBox);
            AddField(pivToolbar, "Med px", pivMedianThresholdTextBox);

            var metrics = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 6,
                RowCount = 2,
                Padding = new Padding(0, 6, 0, 6),
            };
            for (int i = 0; i < 6; i++)
            {
                metrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 6F));
            }
            metrics.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            metrics.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            root.Controls.Add(metrics, 0, 1);
            metrics.Controls.Add(angleTile, 0, 0);
            metrics.Controls.Add(speedTile, 1, 0);
            metrics.Controls.Add(rpmTile, 2, 0);
            metrics.Controls.Add(maxLinearTile, 3, 0);
            metrics.Controls.Add(currentTile, 4, 0);
            metrics.Controls.Add(torqueTile, 5, 0);
            metrics.Controls.Add(mechPowerTile, 0, 1);
            metrics.Controls.Add(elecPowerTile, 1, 1);
            metrics.Controls.Add(mechEnergyTile, 2, 1);
            metrics.Controls.Add(elecEnergyTile, 3, 1);
            metrics.Controls.Add(efficiencyTile, 4, 1);
            metrics.Controls.Add(effectiveVoltageTile, 5, 1);

            statusLabel.Dock = DockStyle.Fill;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.ForeColor = Color.FromArgb(44, 58, 72);
            statusLabel.Text = "Estado: sin conexion";
            root.Controls.Add(statusLabel, 0, 2);

            plotPanel.Dock = DockStyle.Fill;
            root.Controls.Add(plotPanel, 0, 3);

            logTextBox.Dock = DockStyle.Fill;
            logTextBox.Multiline = true;
            logTextBox.ScrollBars = ScrollBars.Vertical;
            logTextBox.ReadOnly = true;
            logTextBox.BackColor = Color.White;
            logTextBox.BorderStyle = BorderStyle.FixedSingle;
            root.Controls.Add(logTextBox, 0, 4);

            refreshButton.Click += (sender, args) => RefreshPorts();
            connectButton.Click += (sender, args) => ToggleConnection();
            startButton.Click += (sender, args) => StartCycle();
            videoOnlyButton.Click += (sender, args) => StartCycleWithVideoOnly();
            videoTrackerButton.Click += (sender, args) => StartCycleWithVideoTracker();
            videoPivButton.Click += (sender, args) => StartCycleWithVideoPiv();
            stopButton.Click += (sender, args) =>
            {
                if (isSimulating)
                {
                    StopSimulationWithTerminalState("STOPPED");
                }
                else
                {
                    SendCommand("STOP");
                }
            };
            zeroButton.Click += (sender, args) => SendCommand("ZERO");
            applyConfigButton.Click += (sender, args) => ApplyConfigOnly();
            simulateButton.Click += (sender, args) =>
            {
                if (isSimulating)
                {
                    StopSimulationWithTerminalState("STOPPED");
                }
                else
                {
                    StartSimulation();
                }
            };
        }

        private static void SetTextBox(TextBox box, string text, int width)
        {
            box.Width = width;
            box.Text = text;
        }

        private IEnumerable<KeyValuePair<string, TextBox>> PersistedTextBoxes()
        {
            yield return new KeyValuePair<string, TextBox>("experiment_name", experimentNameTextBox);
            yield return new KeyValuePair<string, TextBox>("water_depth", waterDepthTextBox);
            yield return new KeyValuePair<string, TextBox>("motor_k", kTextBox);
            yield return new KeyValuePair<string, TextBox>("current_reference", irefTextBox);
            yield return new KeyValuePair<string, TextBox>("forward_voltage", voltageTextBox);
            yield return new KeyValuePair<string, TextBox>("start_delay_ms", startDelayMsTextBox);
            yield return new KeyValuePair<string, TextBox>("forward_ms", forwardMsTextBox);
            yield return new KeyValuePair<string, TextBox>("return_pause_ms", pauseMsTextBox);
            yield return new KeyValuePair<string, TextBox>("sample_hz", sampleHzTextBox);
            yield return new KeyValuePair<string, TextBox>("return_speed", returnSpeedTextBox);
            yield return new KeyValuePair<string, TextBox>("zero_tolerance", toleranceTextBox);
            yield return new KeyValuePair<string, TextBox>("current_filter_alpha", filterAlphaTextBox);
            yield return new KeyValuePair<string, TextBox>("velocity_filter_alpha", velocityAlphaTextBox);
            yield return new KeyValuePair<string, TextBox>("pid_kp", pidKpTextBox);
            yield return new KeyValuePair<string, TextBox>("pid_ki", pidKiTextBox);
            yield return new KeyValuePair<string, TextBox>("pid_kd", pidKdTextBox);
            yield return new KeyValuePair<string, TextBox>("adb_path", adbPathTextBox);
            yield return new KeyValuePair<string, TextBox>("camera_focus", focusTapTextBox);
            yield return new KeyValuePair<string, TextBox>("camera_swipe", swipeTextBox);
            yield return new KeyValuePair<string, TextBox>("camera_record", recordTapTextBox);
            yield return new KeyValuePair<string, TextBox>("video_seconds", videoSecondsTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_fps", pivFpsTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_pixels_per_meter", pivPixelsPerMeterTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_roi", pivRoiTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_window", pivWindowSizeTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_overlap", pivOverlapTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_search", pivSearchRadiusTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_frame_step", pivFrameStepTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_correlation", pivSig2NoiseTextBox);
            yield return new KeyValuePair<string, TextBox>("piv_median_threshold", pivMedianThresholdTextBox);
        }

        private string UiSettingsPath()
        {
            return Path.Combine(Application.StartupPath, "wave_controller_settings.ini");
        }

        private void LoadUiSettings()
        {
            string path = UiSettingsPath();
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    int separator = line.IndexOf('=');
                    if (separator <= 0)
                    {
                        continue;
                    }

                    values[line.Substring(0, separator).Trim()] = line.Substring(separator + 1);
                }

                foreach (KeyValuePair<string, TextBox> entry in PersistedTextBoxes())
                {
                    string value;
                    if (values.TryGetValue(entry.Key, out value))
                    {
                        entry.Value.Text = value;
                    }
                }

                string baudText;
                decimal savedBaud;
                if (values.TryGetValue("baud", out baudText) &&
                    decimal.TryParse(baudText, NumberStyles.Integer, CultureInfo.InvariantCulture, out savedBaud))
                {
                    baudBox.Value = Math.Max(baudBox.Minimum, Math.Min(baudBox.Maximum, savedBaud));
                }

                string binaryText;
                bool savedBinary;
                if (values.TryGetValue("binary_telemetry", out binaryText) && bool.TryParse(binaryText, out savedBinary))
                {
                    binaryTelemetryCheckBox.Checked = savedBinary;
                }

                string savedPort;
                if (values.TryGetValue("serial_port", out savedPort) && portCombo.Items.Contains(savedPort))
                {
                    portCombo.SelectedItem = savedPort;
                }

                AppendLog("Configuracion anterior restaurada.");
            }
            catch (Exception ex)
            {
                AppendLog("No se pudo restaurar la configuracion anterior: " + ex.Message);
            }
        }

        private void SaveUiSettings()
        {
            try
            {
                var lines = new List<string>();
                lines.Add("# Wave Channel Controller - ultima configuracion");
                lines.Add("serial_port=" + (portCombo.SelectedItem == null ? string.Empty : portCombo.SelectedItem.ToString()));
                lines.Add("baud=" + baudBox.Value.ToString(CultureInfo.InvariantCulture));
                lines.Add("binary_telemetry=" + binaryTelemetryCheckBox.Checked.ToString(CultureInfo.InvariantCulture));
                foreach (KeyValuePair<string, TextBox> entry in PersistedTextBoxes())
                {
                    string value = (entry.Value.Text ?? string.Empty).Replace("\r", string.Empty).Replace("\n", string.Empty);
                    lines.Add(entry.Key + "=" + value);
                }

                File.WriteAllLines(UiSettingsPath(), lines.ToArray(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                AppendLog("No se pudo guardar la configuracion: " + ex.Message);
            }
        }

        private static void AddField(FlowLayoutPanel panel, string label, Control control)
        {
            panel.Controls.Add(MakeLabel(label));
            panel.Controls.Add(control);
        }

        private static Label MakeLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = false,
                Width = Math.Max(44, text.Length * 7 + 12),
                Height = 28,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(6, 4, 2, 4),
            };
        }

        private static void ConfigureButton(Button button, string text, int width)
        {
            button.Text = text;
            button.Width = width;
            button.Height = 30;
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = Color.FromArgb(180, 190, 200);
            button.BackColor = Color.White;
            button.Margin = new Padding(4, 3, 4, 4);
        }

        private void RefreshPorts()
        {
            string selected = portCombo.SelectedItem as string;
            portCombo.Items.Clear();
            foreach (string port in SerialPort.GetPortNames().OrderBy(NaturalPortKey))
            {
                portCombo.Items.Add(port);
            }

            if (!string.IsNullOrEmpty(selected) && portCombo.Items.Contains(selected))
            {
                portCombo.SelectedItem = selected;
            }
            else if (portCombo.Items.Count > 0)
            {
                portCombo.SelectedIndex = 0;
            }
        }

        private static string NaturalPortKey(string port)
        {
            if (port.StartsWith("COM", StringComparison.OrdinalIgnoreCase))
            {
                int number;
                if (int.TryParse(port.Substring(3), out number))
                {
                    return number.ToString("D5", CultureInfo.InvariantCulture);
                }
            }
            return port;
        }

        private void ToggleConnection()
        {
            if (serialPort != null && serialPort.IsOpen)
            {
                CloseSerial();
                return;
            }

            if (portCombo.SelectedItem == null)
            {
                MessageBox.Show(this, "Selecciona un puerto COM.", "Puerto serie", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string portName = portCombo.SelectedItem.ToString();
                serialPort = new SerialPort(portName, (int)baudBox.Value)
                {
                    NewLine = "\n",
                    DtrEnable = true,
                    RtsEnable = true,
                    ReadTimeout = 500,
                    WriteTimeout = 500,
                };
                serialPort.DataReceived += SerialDataReceived;
                serialPort.Open();
                ClearSerialParserBuffers();
                SetConnectedState(true);
                AppendLog("Conectado a " + portName + ".");
                connectProbeTimer.Start();
            }
            catch (Exception ex)
            {
                CloseSerial();
                MessageBox.Show(this, ex.Message, "No se pudo conectar", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CloseSerial()
        {
            CloseDataFile("conexion cerrada");
            connectProbeTimer.Stop();
            try
            {
                if (serialPort != null)
                {
                    serialPort.DataReceived -= SerialDataReceived;
                    if (serialPort.IsOpen)
                    {
                        serialPort.Close();
                    }
                    serialPort.Dispose();
                }
            }
            catch
            {
            }
            finally
            {
                serialPort = null;
                ClearSerialParserBuffers();
                SetConnectedState(false);
            }
        }

        private void SetConnectedState(bool connected)
        {
            connectButton.Text = connected ? "Desconectar" : "Conectar";
            portCombo.Enabled = !connected;
            baudBox.Enabled = !connected;
            binaryTelemetryCheckBox.Enabled = !connected;
            refreshButton.Enabled = !connected;
            startButton.Enabled = connected && !videoPivWorkflowActive;
            videoOnlyButton.Enabled = connected && !videoPivWorkflowActive;
            videoTrackerButton.Enabled = connected && !videoPivWorkflowActive;
            videoPivButton.Enabled = connected && !videoPivWorkflowActive;
            stopButton.Enabled = connected;
            zeroButton.Enabled = connected;
            applyConfigButton.Enabled = connected;
            simulateButton.Enabled = !connected || isSimulating;
            if (!connected)
            {
                statusLabel.Text = "Estado: sin conexion";
            }
        }

        private void SerialDataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                int bytesToRead = serialPort.BytesToRead;
                if (bytesToRead <= 0)
                {
                    return;
                }

                byte[] buffer = new byte[bytesToRead];
                int bytesRead = serialPort.Read(buffer, 0, bytesToRead);
                if (bytesRead > 0)
                {
                    lock (serialSync)
                    {
                        ConsumeSerialBytes(buffer, bytesRead);
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog("Serial error: " + ex.Message);
            }
        }

        private void ConsumeSerialBytes(byte[] buffer, int length)
        {
            for (int i = 0; i < length; i++)
            {
                serialBytes.Add(buffer[i]);
            }

            while (SerialBufferedCount > 0)
            {
                if (SerialBufferedCount >= LegacyBinaryPacketSize &&
                    SerialByteAt(0) == BinaryHeader0 &&
                    SerialByteAt(1) == BinaryHeader1)
                {
                    if (SerialBufferedCount < BinaryPacketSize)
                    {
                        return;
                    }

                    if (TryConsumeBinaryPacket(BinaryPacketSize) ||
                        TryConsumeBinaryPacket(LegacyBinaryPacketSize))
                    {
                        continue;
                    }

                    ConsumeBufferedBytes(1);
                    continue;
                }

                int newlineIndex = FindBufferedByte((byte)'\n');
                if (newlineIndex < 0)
                {
                    int headerIndex = FindBinaryHeaderIndex();
                    if (headerIndex > 0)
                    {
                        ConsumeBufferedBytes(headerIndex);
                        continue;
                    }

                    if (SerialBufferedCount > SerialParserMaxBufferedBytes)
                    {
                        ConsumeBufferedBytes(SerialBufferedCount - BinaryPacketSize);
                    }
                    return;
                }

                byte[] lineBytes = CopyBufferedBytes(newlineIndex + 1);
                ConsumeBufferedBytes(newlineIndex + 1);
                string line;
                if (TryDecodeSerialTextLine(lineBytes, out line))
                {
                    HandleSerialLine(line);
                }
            }
        }

        private int SerialBufferedCount
        {
            get { return serialBytes.Count - serialByteStartIndex; }
        }

        private byte SerialByteAt(int index)
        {
            return serialBytes[serialByteStartIndex + index];
        }

        private void ConsumeBufferedBytes(int count)
        {
            if (count <= 0)
            {
                return;
            }

            serialByteStartIndex += Math.Min(count, SerialBufferedCount);
            if (serialByteStartIndex >= serialBytes.Count)
            {
                serialBytes.Clear();
                serialByteStartIndex = 0;
                return;
            }

            if (serialByteStartIndex >= SerialParserCompactThresholdBytes ||
                serialByteStartIndex > serialBytes.Count / 2)
            {
                serialBytes.RemoveRange(0, serialByteStartIndex);
                serialByteStartIndex = 0;
            }
        }

        private byte[] CopyBufferedBytes(int count)
        {
            byte[] bytes = new byte[count];
            for (int i = 0; i < count; i++)
            {
                bytes[i] = SerialByteAt(i);
            }
            return bytes;
        }

        private int FindBufferedByte(byte value)
        {
            for (int i = 0; i < SerialBufferedCount; i++)
            {
                if (SerialByteAt(i) == value)
                {
                    return i;
                }
            }

            return -1;
        }

        private void ClearSerialParserBuffers()
        {
            serialBuffer.Clear();
            serialBytes.Clear();
            serialByteStartIndex = 0;
        }

        private static bool TryDecodeSerialTextLine(byte[] lineBytes, out string line)
        {
            line = string.Empty;
            if (lineBytes == null || lineBytes.Length == 0)
            {
                return false;
            }

            for (int i = 0; i < lineBytes.Length; i++)
            {
                byte value = lineBytes[i];
                if (value == '\r' || value == '\n' || value == '\t')
                {
                    continue;
                }

                if (value < 32 || value > 126)
                {
                    return false;
                }
            }

            string decoded = Encoding.ASCII.GetString(lineBytes).Trim('\r', '\n', ' ');
            if (decoded.Length == 0 || !IsExpectedSerialTextLine(decoded))
            {
                return false;
            }

            line = decoded;
            return true;
        }

        private static bool IsExpectedSerialTextLine(string line)
        {
            return line.StartsWith("DATA,", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("RAW,", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("R,", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("CFG,", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("READY", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("MSG,", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("STATE,", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsLoggableSerialTextLine(string line)
        {
            return line.StartsWith("READY", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("MSG,", StringComparison.OrdinalIgnoreCase) ||
                   line.StartsWith("STATE,", StringComparison.OrdinalIgnoreCase);
        }

        private int FindBinaryHeaderIndex()
        {
            for (int i = 0; i < SerialBufferedCount - 1; i++)
            {
                if (SerialByteAt(i) == BinaryHeader0 && SerialByteAt(i + 1) == BinaryHeader1)
                {
                    return i;
                }
            }

            return -1;
        }

        private bool TryConsumeBinaryPacket(int packetSize)
        {
            if (SerialBufferedCount < packetSize)
            {
                return false;
            }

            byte checksum = 0;
            for (int i = 0; i < packetSize - 1; i++)
            {
                checksum ^= SerialByteAt(i);
            }

            if (checksum != SerialByteAt(packetSize - 1))
            {
                return false;
            }

            byte[] packet = CopyBufferedBytes(packetSize);
            ConsumeBufferedBytes(packetSize);
            ParseBinaryTelemetry(packet);
            return true;
        }

        private void ConsumeSerialText(string text)
        {
            serialBuffer.Append(text);
            while (true)
            {
                string buffer = serialBuffer.ToString();
                int newlineIndex = buffer.IndexOf('\n');
                if (newlineIndex < 0)
                {
                    return;
                }

                string line = buffer.Substring(0, newlineIndex).Trim('\r', '\n', ' ');
                serialBuffer.Remove(0, newlineIndex + 1);
                if (line.Length > 0 && IsExpectedSerialTextLine(line))
                {
                    HandleSerialLine(line);
                }
            }
        }

        private void HandleSerialLine(string line)
        {
            if (line.StartsWith("DATA,", StringComparison.OrdinalIgnoreCase))
            {
                ParseTelemetry(line);
                return;
            }

            if (line.StartsWith("RAW,", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("R,", StringComparison.OrdinalIgnoreCase))
            {
                ParseRawTelemetry(line);
                return;
            }

            if (line.StartsWith("CFG,", StringComparison.OrdinalIgnoreCase))
            {
                RunOnUiThread(new Action(() =>
                {
                    ParseConfig(line);
                    AppendLog(line);
                }));
                return;
            }

            if (IsLoggableSerialTextLine(line))
            {
                AppendLog(line);
            }
        }

        private void ParseTelemetry(string line)
        {
            string[] parts = line.Split(',');
            if (parts.Length < 21)
            {
                AppendLog("DATA invalido para el sketch nuevo: " + line);
                return;
            }

            var sample = new DataSample();
            bool hasEffectiveVoltage = parts.Length >= 22;
            if (!TryParseInvariant(parts[1], out sample.ElapsedMs) ||
                !TryParseInt(parts[3], out sample.Repetition) ||
                !TryParseInt(parts[4], out sample.TotalRepetitions) ||
                !TryParseInvariant(parts[5], out sample.AngleDeg) ||
                !TryParseInvariant(parts[6], out sample.LinearVelocityMps) ||
                !TryParseInvariant(parts[7], out sample.Rpm) ||
                !TryParseInvariant(parts[8], out sample.ForwardMeanLinearVelocityMps) ||
                !TryParseInvariant(parts[9], out sample.CurrentRawA) ||
                !TryParseInvariant(parts[10], out sample.CurrentA) ||
                !TryParseInvariant(parts[11], out sample.TorqueNm) ||
                !TryParseInvariant(parts[12], out sample.MechanicalPowerW) ||
                !TryParseInvariant(parts[13], out sample.MechanicalEnergyJ))
            {
                AppendLog("DATA no numerico: " + line);
                return;
            }

            if (hasEffectiveVoltage)
            {
                if (!TryParseInvariant(parts[14], out sample.EffectiveVoltageV) ||
                    !TryParseInvariant(parts[15], out sample.ElectricalPowerW) ||
                    !TryParseInvariant(parts[16], out sample.ElectricalEnergyJ) ||
                    !TryParseInvariant(parts[17], out sample.EfficiencyPct) ||
                    !TryParseInvariant(parts[18], out sample.Pwm))
                {
                    AppendLog("DATA no numerico: " + line);
                    return;
                }
            }
            else
            {
                if (!TryParseInvariant(parts[14], out sample.ElectricalPowerW) ||
                    !TryParseInvariant(parts[15], out sample.ElectricalEnergyJ) ||
                    !TryParseInvariant(parts[16], out sample.EfficiencyPct) ||
                    !TryParseInvariant(parts[17], out sample.Pwm))
                {
                    AppendLog("DATA no numerico: " + line);
                    return;
                }

                sample.EffectiveVoltageV = NominalSupplyVoltageV * Math.Min(255.0, Math.Abs(sample.Pwm)) / 255.0;
            }

            sample.Timestamp = DateTime.Now;
            sample.State = parts[2];
            int tailIndex = hasEffectiveVoltage ? 19 : 18;
            sample.Turns = parts[tailIndex];
            sample.RawAs5600 = parts[tailIndex + 1];
            sample.EncoderOk = parts[tailIndex + 2] == "1" ? "OK" : "FALLA";

            HandleComputedSample(sample);
        }

        private void HandleComputedSample(DataSample sample)
        {
            if (sample.ForwardMeanLinearVelocityMps > 0.0)
            {
                observedForwardMeanVelocityMps = sample.ForwardMeanLinearVelocityMps;
            }
            bool activeState = IsActiveRunState(sample.State);
            bool terminalState = IsTerminalState(sample.State);
            bool ignorePreStartTerminal = terminalState &&
                                          waitingForStartResponse &&
                                          !dataRunStarted &&
                                          IsIgnorablePreStartTerminalState(sample.State);

            if (ignorePreStartTerminal)
            {
                return;
            }

            if (ShouldUpdateVisualTelemetry(terminalState))
            {
                RunOnUiThread(new Action(() =>
                {
                    UpdateMetrics(sample);
                    plotPanel.AddSample(sample);
                }));
            }

            if (activeState)
            {
                dataRunStarted = true;
                waitingForStartResponse = false;
            }

            bool shouldWriteSample = dataWriter != null &&
                                     (activeState || dataRunStarted || (terminalState && waitingForStartResponse));
            if (shouldWriteSample)
            {
                runSamples.Add(sample);
                WriteDataSample(sample);
            }

            if (terminalState && dataWriter != null && (dataRunStarted || waitingForStartResponse))
            {
                waitingForStartResponse = false;
                CloseDataFile("ciclo finalizado: " + sample.State);
            }
        }

        private void ParseRawTelemetry(string line)
        {
            string[] parts = line.Split(',');
            if (parts.Length < 9)
            {
                AppendLog("RAW invalido: " + line);
                return;
            }

            double elapsedUs;
            long positionCounts;
            int turns;
            int rawAs5600;
            int currentAdc;
            double pwm;
            int encoderOk;
            int payloadOffset = parts.Length >= 11 ? 2 : 0;
            if (!TryParseInvariant(parts[1], out elapsedUs) ||
                !long.TryParse(parts[3 + payloadOffset], NumberStyles.Integer, CultureInfo.InvariantCulture, out positionCounts) ||
                !TryParseInt(parts[4 + payloadOffset], out turns) ||
                !TryParseInt(parts[5 + payloadOffset], out rawAs5600) ||
                !TryParseInt(parts[6 + payloadOffset], out currentAdc) ||
                !TryParseInvariant(parts[7 + payloadOffset], out pwm) ||
                !TryParseInt(parts[8 + payloadOffset], out encoderOk))
            {
                AppendLog("RAW no numerico: " + line);
                return;
            }

            HandleRawTelemetryFields(elapsedUs, parts[2], positionCounts, turns, rawAs5600, currentAdc, pwm, encoderOk);
        }

        private void ParseBinaryTelemetry(byte[] packet)
        {
            double elapsedUs = ReadUInt32Le(packet, 2);
            int sampleIndex = -1;
            int overrunCount = 0;
            string stateToken;
            long positionCounts;
            int rawAs5600;
            int currentAdc;
            double pwm;
            int encoderOk;

            if (packet.Length >= BinaryPacketSize)
            {
                sampleIndex = ReadUInt16Le(packet, 6);
                stateToken = packet[8].ToString(CultureInfo.InvariantCulture);
                positionCounts = ReadInt32Le(packet, 9);
                rawAs5600 = ReadUInt16Le(packet, 13);
                currentAdc = ReadUInt16Le(packet, 15);
                pwm = ReadInt16Le(packet, 17);
                encoderOk = (packet[19] & 0x01) != 0 ? 1 : 0;
                overrunCount = packet[20];
            }
            else
            {
                stateToken = packet[6].ToString(CultureInfo.InvariantCulture);
                positionCounts = ReadInt32Le(packet, 7);
                rawAs5600 = ReadUInt16Le(packet, 11);
                currentAdc = ReadUInt16Le(packet, 13);
                pwm = ReadInt16Le(packet, 15);
                encoderOk = (packet[17] & 0x01) != 0 ? 1 : 0;
            }

            int turns = CountsToWholeTurns(positionCounts);

            HandleRawTelemetryFields(elapsedUs, stateToken, positionCounts, turns, rawAs5600, currentAdc, pwm, encoderOk, sampleIndex, overrunCount);
        }

        private void HandleRawTelemetryFields(
            double elapsedUs,
            string stateToken,
            long positionCounts,
            int turns,
            int rawAs5600,
            int currentAdc,
            double pwm,
            int encoderOk,
            int sampleIndex = -1,
            int overrunCount = 0)
        {
            RunSettings settings = currentRunSettings;
            string state = ParseStateToken(stateToken);
            double kMotor = settings != null ? settings.KMotor : ReadDoubleOrDefault(kTextBox, 0.020);
            double iref = settings != null ? settings.CurrentReferenceA : ReadDoubleOrDefault(irefTextBox, 0.0);
            double alpha = settings != null ? settings.FilterAlpha : ReadDoubleOrDefault(filterAlphaTextBox, 0.25);
            alpha = Math.Max(0.01, Math.Min(1.0, alpha));
            double velocityAlpha = settings != null ? settings.VelocityFilterAlpha : ReadDoubleOrDefault(velocityAlphaTextBox, 0.65);
            velocityAlpha = Math.Max(0.01, Math.Min(1.0, velocityAlpha));

            if (double.IsNaN(runElapsedOriginUs) && IsActiveRunState(state))
            {
                runElapsedOriginUs = elapsedUs;
            }

            double angleDeg = positionCounts * 360.0 / EncoderCountsPerRev;
            double elapsedMs = double.IsNaN(runElapsedOriginUs) ? 0.0 : Math.Max(0.0, (elapsedUs - runElapsedOriginUs) / 1000.0);
            double dtSeconds = 0.0;
            double linearVelocity = 0.0;
            double rpm = 0.0;
            bool velocitySampleValid = false;
            int sampleIndexDelta = 0;
            if (sampleIndex >= 0 && lastSampleIndex >= 0)
            {
                sampleIndexDelta = sampleIndex - lastSampleIndex;
                if (sampleIndexDelta < 0)
                {
                    sampleIndexDelta += 65536;
                }
            }
            if (sampleIndexDelta > 0 && settings != null && settings.SampleUs > 0)
            {
                dtSeconds = sampleIndexDelta * settings.SampleUs / 1000000.0;
            }
            else if (!double.IsNaN(lastRawElapsedUs) && elapsedUs > lastRawElapsedUs)
            {
                dtSeconds = (elapsedUs - lastRawElapsedUs) / 1000000.0;
            }

            if (dtSeconds > 0.0)
            {
                if (dtSeconds >= MinVelocityDtSeconds)
                {
                    long deltaCounts = positionCounts - lastRawPositionCounts;
                    double candidateRpm = (deltaCounts / EncoderCountsPerRev) * 60.0 / dtSeconds;
                    double candidateLinearVelocity = candidateRpm * Math.PI * PulleyDiameterM / 60.0;
                    if (Math.Abs(candidateLinearVelocity) <= MaxReasonableLinearVelocityMps)
                    {
                        linearVelocity = candidateLinearVelocity;
                        rpm = candidateRpm;
                        velocitySampleValid = true;
                    }
                }
            }

            lastRawElapsedUs = elapsedUs;
            lastRawPositionCounts = positionCounts;
            lastSampleIndex = sampleIndex;
            if (!appVelocityInitialized)
            {
                if (velocitySampleValid)
                {
                    appFilteredLinearVelocityMps = linearVelocity;
                    appVelocityInitialized = true;
                }
                else
                {
                    appFilteredLinearVelocityMps = 0.0;
                }
            }
            else if (velocitySampleValid)
            {
                appFilteredLinearVelocityMps += velocityAlpha * (linearVelocity - appFilteredLinearVelocityMps);
            }

            linearVelocity = appFilteredLinearVelocityMps;
            rpm = linearVelocity * 60.0 / (TwoPi * PulleyRadiusM);
            UpdateForwardMeanVelocity(state, positionCounts, settings);

            double adcVoltage = currentAdc * AdcReferenceVoltage / AdcMaxCounts;
            double currentRawA = (acs712ZeroVoltage - adcVoltage) / Acs712SensitivityVPerA;
            if (!appCurrentInitialized)
            {
                appFilteredCurrentA = currentRawA;
                appCurrentInitialized = true;
            }
            else
            {
                appFilteredCurrentA += alpha * (currentRawA - appFilteredCurrentA);
            }

            double torque = kMotor * Math.Max(Math.Abs(appFilteredCurrentA) - iref, 0.0);
            double omegaForPower = Math.Abs(linearVelocity / PulleyRadiusM);
            double mechanicalPower = torque * omegaForPower;
            double effectiveVoltage = NominalSupplyVoltageV * Math.Min(255.0, Math.Abs(pwm)) / 255.0;
            double electricalPower = effectiveVoltage * Math.Abs(appFilteredCurrentA);
            double efficiency = electricalPower > 0.05 ? 100.0 * mechanicalPower / electricalPower : 0.0;

            if (dtSeconds > 0.0 && dtSeconds < 1.0 && IsActiveRunState(state))
            {
                appMechanicalEnergyJ += mechanicalPower * dtSeconds;
                appElectricalEnergyJ += electricalPower * dtSeconds;
            }

            var sample = new DataSample
            {
                Timestamp = DateTime.Now,
                ElapsedMs = elapsedMs,
                DtMs = dtSeconds * 1000.0,
                State = state,
                Repetition = 1,
                TotalRepetitions = 1,
                AngleDeg = angleDeg,
                LinearVelocityMps = linearVelocity,
                Rpm = rpm,
                ForwardMeanLinearVelocityMps = appForwardMeanLinearVelocityMps,
                CurrentRawA = currentRawA,
                CurrentA = appFilteredCurrentA,
                TorqueNm = torque,
                MechanicalPowerW = mechanicalPower,
                MechanicalEnergyJ = appMechanicalEnergyJ,
                EffectiveVoltageV = effectiveVoltage,
                ElectricalPowerW = electricalPower,
                ElectricalEnergyJ = appElectricalEnergyJ,
                EfficiencyPct = efficiency,
                Pwm = pwm,
                Turns = turns.ToString(CultureInfo.InvariantCulture),
                RawAs5600 = rawAs5600.ToString(CultureInfo.InvariantCulture),
                EncoderOk = encoderOk == 1 ? "OK" : "FALLA",
                SampleIndex = sampleIndex,
                OverrunCount = overrunCount,
            };

            HandleComputedSample(sample);
        }

        private void UpdateForwardMeanVelocity(string state, long positionCounts, RunSettings settings)
        {
            bool isForward = string.Equals(state, "FORWARD", StringComparison.OrdinalIgnoreCase);
            if (isForward)
            {
                if (!appForwardTracking)
                {
                    appForwardTracking = true;
                    appForwardStartPositionCounts = positionCounts;
                }

                appForwardLastPositionCounts = positionCounts;
                return;
            }

            if (!appForwardTracking)
            {
                return;
            }

            double forwardMs = settings != null ? settings.ForwardMs : ReadDoubleOrDefault(forwardMsTextBox, 880.0);
            double forwardSeconds = Math.Max(0.001, forwardMs / 1000.0);
            double revolutions = Math.Abs((appForwardLastPositionCounts - appForwardStartPositionCounts) / EncoderCountsPerRev);
            appForwardMeanLinearVelocityMps = revolutions * Math.PI * PulleyDiameterM / forwardSeconds;
            observedForwardMeanVelocityMps = appForwardMeanLinearVelocityMps;
            appForwardTracking = false;
        }

        private void UpdateMetrics(DataSample sample)
        {
            angleTile.SetValue(sample.AngleDeg, "0.0");
            speedTile.SetValue(sample.LinearVelocityMps * CmPerMeter, "0.00");
            rpmTile.SetValue(sample.Rpm, "0.0");
            maxLinearTile.SetValue(sample.ForwardMeanLinearVelocityMps * CmPerMeter, "0.00");
            currentTile.SetValue(sample.CurrentA, "0.00");
            torqueTile.SetValue(sample.TorqueNm, "0.000");
            mechPowerTile.SetValue(sample.MechanicalPowerW, "0.00");
            elecPowerTile.SetValue(sample.ElectricalPowerW, "0.00");
            mechEnergyTile.SetValue(sample.MechanicalEnergyJ, "0.00");
            elecEnergyTile.SetValue(sample.ElectricalEnergyJ, "0.00");
            efficiencyTile.SetValue(sample.EfficiencyPct, "0.0");
            effectiveVoltageTile.SetValue(sample.EffectiveVoltageV, "0.00");

            statusLabel.Text = string.Format(
                CultureInfo.InvariantCulture,
                "Estado: {0} | PWM: {1:0} | t: {2:0.0} s | vueltas: {3} | AS5600: {4} | raw: {5}",
                sample.State,
                sample.Pwm,
                sample.ElapsedMs / 1000.0,
                sample.Turns,
                sample.EncoderOk,
                sample.RawAs5600);
        }

        private bool ShouldUpdateVisualTelemetry(bool force)
        {
            DateTime now = DateTime.UtcNow;
            if (force || (now - lastVisualUpdateUtc).TotalMilliseconds >= VisualTelemetryIntervalMs)
            {
                lastVisualUpdateUtc = now;
                return true;
            }

            return false;
        }

        private void ParseConfig(string line)
        {
            string[] parts = line.Split(',');
            if (parts.Length < 15)
            {
                return;
            }

            kTextBox.Text = parts[1];
            irefTextBox.Text = parts[2];
            voltageTextBox.Text = parts[3];
            int baseIndex = 4;
            if (parts.Length >= 18)
            {
                startDelayMsTextBox.Text = parts[4];
                baseIndex = 5;
            }
            else
            {
                startDelayMsTextBox.Text = "0";
            }

            forwardMsTextBox.Text = parts[baseIndex];
            pauseMsTextBox.Text = parts[baseIndex + 1];
            bool hasSamplePeriod = parts.Length >= 17;
            int offset = hasSamplePeriod ? 1 : 0;
            if (hasSamplePeriod)
            {
                double samplePeriodValue;
                if (TryParseInvariant(parts[baseIndex + 2], out samplePeriodValue) && samplePeriodValue > 0.0)
                {
                    double divisor = parts.Length >= 18 ? 1000000.0 : 1000.0;
                    sampleHzTextBox.Text = (divisor / samplePeriodValue).ToString("0.###", CultureInfo.InvariantCulture);
                }
            }

            returnSpeedTextBox.Text = parts[baseIndex + 2 + offset];
            toleranceTextBox.Text = parts[baseIndex + 3 + offset];
            filterAlphaTextBox.Text = parts[baseIndex + 4 + offset];
            pidKpTextBox.Text = parts[baseIndex + 5 + offset];
            pidKiTextBox.Text = parts[baseIndex + 6 + offset];
            pidKdTextBox.Text = parts[baseIndex + 7 + offset];

            double parsedZero;
            if (parts.Length > baseIndex + 10 + offset && TryParseInvariant(parts[baseIndex + 10 + offset], out parsedZero))
            {
                acs712ZeroVoltage = parsedZero;
            }

            int binaryIndex = baseIndex + 12 + offset;
            int binaryValue;
            if (parts.Length > binaryIndex && TryParseInt(parts[binaryIndex], out binaryValue))
            {
                binaryTelemetryCheckBox.Checked = binaryValue != 0;
            }
        }

        private void ApplyConfigOnly()
        {
            RunSettings settings;
            if (!TryReadSettings(out settings))
            {
                return;
            }

            SendConfigCommands(settings);
        }

        private void StartCycle()
        {
            StartCycleCore(null);
        }

        private void StartCycleWithVideoOnly()
        {
            CameraWorkflowSettings cameraSettings;
            if (!TryReadCameraWorkflowSettings(false, out cameraSettings))
            {
                return;
            }

            cameraSettings.RunPiv = false;
            StartCycleCore(cameraSettings);
        }

        private void StartCycleWithVideoTracker()
        {
            CameraWorkflowSettings cameraSettings;
            if (!TryReadCameraWorkflowSettings(false, out cameraSettings))
            {
                return;
            }

            cameraSettings.RunPiv = false;
            cameraSettings.RunWaveTracker = true;
            StartCycleCore(cameraSettings);
        }

        private void StartCycleWithVideoPiv()
        {
            CameraWorkflowSettings cameraSettings;
            if (!TryReadCameraWorkflowSettings(true, out cameraSettings))
            {
                return;
            }

            cameraSettings.RunPiv = true;
            cameraSettings.RunWaveTracker = false;
            StartCycleCore(cameraSettings);
        }

        private void StartCycleCore(CameraWorkflowSettings cameraSettings)
        {
            if (serialPort == null || !serialPort.IsOpen)
            {
                AppendLog("Sin conexion.");
                return;
            }

            RunSettings settings;
            if (!TryReadSettings(out settings))
            {
                return;
            }

            try
            {
                serialPort.DiscardInBuffer();
                lock (serialSync)
                {
                    ClearSerialParserBuffers();
                }
            }
            catch
            {
            }

            currentRunSettings = settings;
            if (!PrepareDataFileForRun(settings))
            {
                return;
            }

            string dataFilePath = currentDataFilePath;
            string runBaseName = Path.GetFileNameWithoutExtension(dataFilePath);
            string dataDirectory = Path.GetDirectoryName(dataFilePath);

            ResetAppCalculations();
            observedForwardMeanVelocityMps = 0.0;
            runSamples.Clear();
            plotPanel.ClearSamples();
            dataRunStarted = false;
            waitingForStartResponse = false;
            runStartUtc = DateTime.UtcNow;

            SendConfigCommands(settings);
            System.Threading.Thread.Sleep(100);
            if (cameraSettings == null)
            {
                waitingForStartResponse = true;
                SendCommand("START");
            }
            else
            {
                cameraSettings.RunBaseName = runBaseName;
                cameraSettings.VideoDirectory = dataDirectory;
                if (cameraSettings.RunPiv)
                {
                    cameraSettings.PivOutputDirectory = Path.Combine(dataDirectory, "piv");
                }
                if (cameraSettings.RunWaveTracker)
                {
                    cameraSettings.WaveTrackerOutputDirectory = Path.Combine(dataDirectory, "tracker");
                }

                StartCameraWorkflow(cameraSettings);
            }
        }

        private bool TryReadCameraWorkflowSettings(bool readPivSettings, out CameraWorkflowSettings settings)
        {
            settings = new CameraWorkflowSettings();
            settings.AdbPath = (adbPathTextBox.Text ?? string.Empty).Trim();
            if (settings.AdbPath.Length == 0)
            {
                MessageBox.Show(this, "Indica la ruta de adb.exe.", "ADB", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (!File.Exists(settings.AdbPath))
            {
                MessageBox.Show(this, "No se encontro adb.exe en: " + settings.AdbPath, "ADB", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (!TryReadTap(focusTapTextBox, "Coordenada de enfoque", out settings.FocusX, out settings.FocusY))
            {
                return false;
            }

            if (!TryReadSwipe(swipeTextBox, "Coordenadas de deslizar", out settings.SwipeStartX, out settings.SwipeStartY, out settings.SwipeEndX, out settings.SwipeEndY))
            {
                return false;
            }

            if (!TryReadTap(recordTapTextBox, "Coordenada de grabacion", out settings.RecordX, out settings.RecordY))
            {
                return false;
            }

            if (!TryReadIntTextBox(videoSecondsTextBox, "Video s", 1, 3600, out settings.DurationSeconds))
            {
                return false;
            }

            if (!readPivSettings)
            {
                settings.FocusDelayMs = 500;
                return true;
            }

            if (!TryReadDoubleTextBox(pivFpsTextBox, "PIV fps", 0.0, 2000.0, out settings.PivFps))
            {
                return false;
            }

            if (!TryReadDoubleTextBox(pivPixelsPerMeterTextBox, "px/m", 0.0, 10000000.0, out settings.PivPixelsPerMeter))
            {
                return false;
            }

            if (!TryReadRoi(
                pivRoiTextBox,
                out settings.PivRoiX,
                out settings.PivRoiY,
                out settings.PivRoiWidth,
                out settings.PivRoiHeight))
            {
                return false;
            }

            if (!TryReadIntTextBox(pivWindowSizeTextBox, "Win", 8, 512, out settings.PivWindowSize))
            {
                return false;
            }

            if (!TryReadIntTextBox(pivOverlapTextBox, "Overlap", 0, 2048, out settings.PivOverlap))
            {
                return false;
            }

            if (!TryReadIntTextBox(pivSearchRadiusTextBox, "Search", 1, 512, out settings.PivSearchRadius))
            {
                return false;
            }

            int searchAreaSize = settings.PivWindowSize + 2 * settings.PivSearchRadius;
            if (settings.PivOverlap >= searchAreaSize)
            {
                MessageBox.Show(this, "Overlap debe ser menor que Win + 2*Search.", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (!TryReadIntTextBox(pivFrameStepTextBox, "Step", 1, 1000, out settings.PivFrameStep))
            {
                return false;
            }

            if (!TryReadDoubleTextBox(pivSig2NoiseTextBox, "S/N", 0.0, 20.0, out settings.PivSig2NoiseThreshold))
            {
                return false;
            }

            if (!TryReadDoubleTextBox(pivMedianThresholdTextBox, "Mediana", 0.0, 1000.0, out settings.PivMedianThreshold))
            {
                return false;
            }

            settings.FocusDelayMs = 500;
            return true;
        }

        private bool TryReadRoi(TextBox box, out int x, out int y, out int width, out int height)
        {
            x = 0;
            y = 0;
            width = 0;
            height = 0;
            string normalized = (box.Text ?? string.Empty)
                .Replace(';', ',')
                .Replace('x', ',')
                .Replace('X', ',');
            string[] parts = normalized.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 4 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out width) ||
                !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out height) ||
                x < 0 || y < 0 || width <= 0 || height <= 0)
            {
                MessageBox.Show(
                    this,
                    "ROI debe tener formato X,Y,ANCHO,ALTO con valores no negativos y dimensiones mayores que cero. Ejemplo: 500,700,300,600.",
                    "ROI PIV invalido",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private bool TryReadSwipe(TextBox box, string name, out int startX, out int startY, out int endX, out int endY)
        {
            startX = 0;
            startY = 0;
            endX = 0;
            endY = 0;
            string normalized = (box.Text ?? string.Empty)
                .Replace(';', ',')
                .Replace('x', ',')
                .Replace('X', ',')
                .Replace('-', ',');
            string[] parts = normalized.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 4 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out startX) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out startY) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out endX) ||
                !int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out endY))
            {
                MessageBox.Show(this, name + " debe tener formato X1,Y1,X2,Y2. Ejemplo: 1150,710,1050,710.", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private bool TryReadTap(TextBox box, string name, out int x, out int y)
        {
            x = 0;
            y = 0;
            string normalized = (box.Text ?? string.Empty)
                .Replace(';', ',')
                .Replace('x', ',')
                .Replace('X', ',');
            string[] parts = normalized.Split(new[] { ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 2 ||
                !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out x) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out y))
            {
                MessageBox.Show(this, name + " debe tener formato X,Y. Ejemplo: 390,545.", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private bool TryReadIntTextBox(TextBox box, string name, int min, int max, out int value)
        {
            value = 0;
            if (!int.TryParse((box.Text ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
            {
                MessageBox.Show(this, name + " debe ser un numero entero.", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (value < min || value > max)
            {
                MessageBox.Show(this, name + " debe estar entre " + min + " y " + max + ".", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private bool TryReadDoubleTextBox(TextBox box, string name, double min, double max, out double value)
        {
            value = 0.0;
            if (!TryParseUserNumber(box.Text, out value))
            {
                MessageBox.Show(this, name + " debe ser numerico.", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            if (value < min || value > max)
            {
                MessageBox.Show(this, name + " debe estar entre " + min.ToString(CultureInfo.InvariantCulture) + " y " + max.ToString(CultureInfo.InvariantCulture) + ".", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }

            return true;
        }

        private void StartCameraWorkflow(CameraWorkflowSettings settings)
        {
            videoPivWorkflowActive = true;
            startButton.Enabled = false;
            videoOnlyButton.Enabled = false;
            videoTrackerButton.Enabled = false;
            videoPivButton.Enabled = false;
            applyConfigButton.Enabled = false;
            zeroButton.Enabled = false;
            AppendLog("Flujo " + CameraWorkflowLabel(settings) + " iniciado.");

            var worker = new System.Threading.Thread(() => RunCameraWorkflow(settings));
            worker.IsBackground = true;
            worker.Start();
        }

        private void RunCameraWorkflow(CameraWorkflowSettings settings)
        {
            bool channelStartSent = false;
            try
            {
                AppendLogFromWorker("ADB: verificando celular.");
                EnsureAdbDeviceReady(settings.AdbPath);

                string latestBefore = FindLatestRemoteVideo(settings.AdbPath);

                RunAdbTap(settings.AdbPath, settings.FocusX, settings.FocusY, "enfoque");
                System.Threading.Thread.Sleep(settings.FocusDelayMs);
                RunAdbSwipe(settings.AdbPath, settings.SwipeStartX, settings.SwipeStartY, settings.SwipeEndX, settings.SwipeEndY, "deslizar");
                System.Threading.Thread.Sleep(500);

                RunAdbTap(settings.AdbPath, settings.RecordX, settings.RecordY, "iniciar grabacion");
                channelStartSent = true;
                AppendLogFromWorker("Grabacion iniciada; enviando START al Arduino.");
                waitingForStartResponse = true;
                SendCommand("START");
                AppendLogFromWorker("START enviado al Arduino.");

                System.Threading.Thread.Sleep(settings.DurationSeconds * 1000);
                RunAdbTap(settings.AdbPath, settings.RecordX, settings.RecordY, "detener grabacion");

                AppendLogFromWorker("Esperando guardado del video en el celular.");
                string remoteVideo = WaitForNewRemoteVideo(settings.AdbPath, latestBefore, 25000);
                Directory.CreateDirectory(settings.VideoDirectory);

                string localVideo = Path.Combine(settings.VideoDirectory, "video.mp4");
                if (File.Exists(localVideo))
                {
                    File.Delete(localVideo);
                }

                AppendLogFromWorker("Copiando video: " + remoteVideo);
                RunProcessChecked(settings.AdbPath, "pull " + QuoteArgument(remoteVideo) + " " + QuoteArgument(localVideo), 180000);
                AppendLogFromWorker("Video guardado en PC: " + localVideo);

                if (settings.RunPiv)
                {
                    RunPivPipeline(localVideo, settings.PivOutputDirectory, settings);
                }
                if (settings.RunWaveTracker)
                {
                    RunWaveTrackerPipeline(localVideo, settings.WaveTrackerOutputDirectory);
                }
            }
            catch (Exception ex)
            {
                AppendLogFromWorker("Flujo " + CameraWorkflowLabel(settings) + " fallo: " + ex.Message);
                if (!channelStartSent)
                {
                    RunOnUiThread(new Action(() => CloseDataFile("flujo " + CameraWorkflowLabel(settings) + " cancelado")));
                }
            }
            finally
            {
                RunOnUiThread(new Action(() =>
                {
                    videoPivWorkflowActive = false;
                    startButton.Enabled = serialPort != null && serialPort.IsOpen && !isSimulating;
                    videoOnlyButton.Enabled = serialPort != null && serialPort.IsOpen && !isSimulating;
                    videoTrackerButton.Enabled = serialPort != null && serialPort.IsOpen && !isSimulating;
                    videoPivButton.Enabled = serialPort != null && serialPort.IsOpen && !isSimulating;
                    applyConfigButton.Enabled = serialPort != null && serialPort.IsOpen && !isSimulating;
                    zeroButton.Enabled = serialPort != null && serialPort.IsOpen && !isSimulating;
                    AppendLog("Flujo " + CameraWorkflowLabel(settings) + " terminado.");
                }));
            }
        }

        private static string CameraWorkflowLabel(CameraWorkflowSettings settings)
        {
            if (settings != null && settings.RunWaveTracker)
            {
                return "video/Tracker";
            }
            return settings != null && settings.RunPiv ? "video/PIV" : "video";
        }

        private void EnsureAdbDeviceReady(string adbPath)
        {
            ProcessResult result = RunProcessChecked(adbPath, "devices", 15000);
            string[] lines = SplitLines(result.StdOut);
            bool hasDevice = false;
            foreach (string line in lines)
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (trimmed.IndexOf("unauthorized", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    throw new InvalidOperationException("ADB esta unauthorized. Acepta el permiso de depuracion USB en el celular.");
                }

                if (trimmed.EndsWith("device", StringComparison.OrdinalIgnoreCase))
                {
                    hasDevice = true;
                }
            }

            if (!hasDevice)
            {
                throw new InvalidOperationException("ADB no detecta ningun celular en estado device.");
            }
        }

        private void RunAdbTap(string adbPath, int x, int y, string label)
        {
            AppendLogFromWorker("ADB tap " + label + ": " + x + "," + y);
            RunProcessChecked(adbPath, "shell input tap " + x.ToString(CultureInfo.InvariantCulture) + " " + y.ToString(CultureInfo.InvariantCulture), 15000);
        }

        private void RunAdbSwipe(string adbPath, int startX, int startY, int endX, int endY, string label)
        {
            AppendLogFromWorker("ADB swipe " + label + ": " + startX + "," + startY + " -> " + endX + "," + endY);
            RunProcessChecked(
                adbPath,
                "shell input swipe " +
                startX.ToString(CultureInfo.InvariantCulture) + " " +
                startY.ToString(CultureInfo.InvariantCulture) + " " +
                endX.ToString(CultureInfo.InvariantCulture) + " " +
                endY.ToString(CultureInfo.InvariantCulture) + " 300",
                15000);
        }

        private string WaitForNewRemoteVideo(string adbPath, string previousRemoteVideo, int timeoutMs)
        {
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            string latest = null;
            while (DateTime.UtcNow < deadline)
            {
                latest = FindLatestRemoteVideo(adbPath);
                if (!string.IsNullOrEmpty(latest) && !string.Equals(latest, previousRemoteVideo, StringComparison.Ordinal))
                {
                    return latest;
                }

                System.Threading.Thread.Sleep(1000);
            }

            if (!string.IsNullOrEmpty(latest))
            {
                throw new InvalidOperationException("No aparecio un video nuevo. Ultimo video detectado: " + latest);
            }

            throw new InvalidOperationException("No se encontro ningun MP4 nuevo en /sdcard/DCIM/Camera.");
        }

        private string FindLatestRemoteVideo(string adbPath)
        {
            ProcessResult result = RunProcess(adbPath, "shell ls -t /sdcard/DCIM/Camera", 15000);
            if (result.ExitCode != 0)
            {
                return null;
            }

            foreach (string line in SplitLines(result.StdOut))
            {
                string fileName = line.Trim();
                if (fileName.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                {
                    return "/sdcard/DCIM/Camera/" + fileName;
                }
            }

            return null;
        }

        private void RunPivPipeline(string localVideo, string outputDirectory, CameraWorkflowSettings settings)
        {
            string scriptPath = Path.Combine(Application.StartupPath, "piv_pipeline.py");
            if (!File.Exists(scriptPath))
            {
                AppendLogFromWorker("PIV omitido: no existe " + scriptPath);
                return;
            }

            Directory.CreateDirectory(outputDirectory);
            AppendLogFromWorker("Procesando PIV: " + localVideo);
            AppendLogFromWorker(
                "ROI PIV: " +
                settings.PivRoiX.ToString(CultureInfo.InvariantCulture) + "," +
                settings.PivRoiY.ToString(CultureInfo.InvariantCulture) + "," +
                settings.PivRoiWidth.ToString(CultureInfo.InvariantCulture) + "," +
                settings.PivRoiHeight.ToString(CultureInfo.InvariantCulture));
            string args = QuoteArgument(scriptPath) +
                " --video " + QuoteArgument(localVideo) +
                " --out-dir " + QuoteArgument(outputDirectory) +
                " --fps " + Format(settings.PivFps) +
                " --meters-per-pixel " + Format(settings.PivPixelsPerMeter > 0.0 ? 1.0 / settings.PivPixelsPerMeter : 0.0) +
                " --roi-x " + settings.PivRoiX.ToString(CultureInfo.InvariantCulture) +
                " --roi-y " + settings.PivRoiY.ToString(CultureInfo.InvariantCulture) +
                " --roi-width " + settings.PivRoiWidth.ToString(CultureInfo.InvariantCulture) +
                " --roi-height " + settings.PivRoiHeight.ToString(CultureInfo.InvariantCulture) +
                " --window-size " + settings.PivWindowSize.ToString(CultureInfo.InvariantCulture) +
                " --overlap " + settings.PivOverlap.ToString(CultureInfo.InvariantCulture) +
                " --search-radius " + settings.PivSearchRadius.ToString(CultureInfo.InvariantCulture) +
                " --frame-step " + settings.PivFrameStep.ToString(CultureInfo.InvariantCulture) +
                " --sig2noise-threshold " + Format(settings.PivSig2NoiseThreshold) +
                " --median-threshold " + Format(settings.PivMedianThreshold) +
                " --threads 1";
            string pythonExecutable = FindPivPythonExecutable();
            AppendLogFromWorker("Python PIV: " + pythonExecutable);
            ProcessResult result = RunProcess(pythonExecutable, args, 3600000);
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException("Python/PIV fallo: " + TrimProcessText(result.StdErr + Environment.NewLine + result.StdOut));
            }

            string output = TrimProcessText(result.StdOut);
            if (output.Length > 0)
            {
                AppendLogFromWorker("PIV: " + output);
            }

            AppendLogFromWorker("Resultados PIV: " + outputDirectory);
        }

        private static string FindPivPythonExecutable()
        {
            DirectoryInfo current = new DirectoryInfo(Application.StartupPath);
            for (int level = 0; level < 6 && current != null; level++)
            {
                string candidate = Path.Combine(current.FullName, ".venv", "Scripts", "python.exe");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
                current = current.Parent;
            }

            return "python";
        }

        private void RunWaveTrackerPipeline(string localVideo, string outputDirectory)
        {
            string trackerRoot = FindWaveTrackerRoot();
            string scriptPath = Path.Combine(trackerRoot, "main.py");
            string configPath = Path.Combine(trackerRoot, "config.yaml");
            if (!File.Exists(scriptPath) || !File.Exists(configPath))
            {
                AppendLogFromWorker("Tracker omitido: no existe " + scriptPath + " o " + configPath);
                return;
            }

            Directory.CreateDirectory(outputDirectory);
            AppendLogFromWorker("Procesando Tracker: " + localVideo);
            string args = QuoteArgument(scriptPath) +
                " --config " + QuoteArgument(configPath) +
                " --video " + QuoteArgument(localVideo) +
                " --out-dir " + QuoteArgument(outputDirectory);
            ProcessResult result = RunProcess("python", args, 3600000);
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException("Python/Tracker fallo: " + TrimProcessText(result.StdErr + Environment.NewLine + result.StdOut));
            }

            string output = TrimProcessText(result.StdOut);
            if (output.Length > 0)
            {
                AppendLogFromWorker("Tracker: " + output);
            }

            AppendLogFromWorker("Resultados Tracker: " + outputDirectory);
        }

        private static string FindWaveTrackerRoot()
        {
            string[] candidates = new[]
            {
                Path.Combine(Application.StartupPath, "wave_tracker"),
                Path.GetFullPath(Path.Combine(Application.StartupPath, "..", "..", "..", "wave_tracker")),
                Path.GetFullPath(Path.Combine(Application.StartupPath, "..", "..", "wave_tracker")),
                Path.GetFullPath(Path.Combine(Application.StartupPath, "..", "wave_tracker")),
            };

            foreach (string candidate in candidates)
            {
                if (File.Exists(Path.Combine(candidate, "main.py")) &&
                    File.Exists(Path.Combine(candidate, "config.yaml")))
                {
                    return candidate;
                }
            }

            return candidates[0];
        }

        private static ProcessResult RunProcessChecked(string fileName, string arguments, int timeoutMs)
        {
            ProcessResult result = RunProcess(fileName, arguments, timeoutMs);
            if (result.ExitCode != 0)
            {
                string message = TrimProcessText(result.StdErr);
                if (message.Length == 0)
                {
                    message = TrimProcessText(result.StdOut);
                }

                throw new InvalidOperationException(Path.GetFileName(fileName) + " fallo con codigo " + result.ExitCode + ": " + message);
            }

            return result;
        }

        private static ProcessResult RunProcess(string fileName, string arguments, int timeoutMs)
        {
            using (var process = new Process())
            {
                var stdout = new StringBuilder();
                var stderr = new StringBuilder();
                process.StartInfo.FileName = fileName;
                process.StartInfo.Arguments = arguments;
                process.StartInfo.UseShellExecute = false;
                process.StartInfo.RedirectStandardOutput = true;
                process.StartInfo.RedirectStandardError = true;
                process.StartInfo.CreateNoWindow = true;
                process.OutputDataReceived += (sender, args) =>
                {
                    if (args.Data != null)
                    {
                        stdout.AppendLine(args.Data);
                    }
                };
                process.ErrorDataReceived += (sender, args) =>
                {
                    if (args.Data != null)
                    {
                        stderr.AppendLine(args.Data);
                    }
                };
                process.Start();
                try
                {
                    string processName = Path.GetFileNameWithoutExtension(fileName);
                    if (processName.StartsWith("python", StringComparison.OrdinalIgnoreCase))
                    {
                        process.PriorityClass = ProcessPriorityClass.BelowNormal;
                    }
                }
                catch
                {
                }

                process.BeginOutputReadLine();
                process.BeginErrorReadLine();

                if (!process.WaitForExit(timeoutMs))
                {
                    try
                    {
                        process.Kill();
                    }
                    catch
                    {
                    }

                    throw new TimeoutException(Path.GetFileName(fileName) + " excedio el tiempo de espera.");
                }

                process.WaitForExit();

                return new ProcessResult
                {
                    ExitCode = process.ExitCode,
                    StdOut = stdout.ToString(),
                    StdErr = stderr.ToString(),
                };
            }
        }

        private static string QuoteArgument(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\\\"") + "\"";
        }

        private static string[] SplitLines(string text)
        {
            return (text ?? string.Empty).Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static string TrimProcessText(string text)
        {
            string trimmed = (text ?? string.Empty).Trim();
            if (trimmed.Length > 700)
            {
                trimmed = trimmed.Substring(trimmed.Length - 700);
            }

            return trimmed.Replace("\r", " ").Replace("\n", " ");
        }

        private void RunOnUiThread(Action action)
        {
            if (IsDisposed)
            {
                return;
            }

            try
            {
                if (InvokeRequired)
                {
                    BeginInvoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (InvalidOperationException)
            {
            }
        }

        private void AppendLogFromWorker(string text)
        {
            RunOnUiThread(new Action(() => AppendLog(text)));
        }

        private void StartSimulation()
        {
            if (serialPort != null && serialPort.IsOpen)
            {
                MessageBox.Show(this, "Desconecta el puerto serie antes de simular.", "Simulacion", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            RunSettings settings;
            if (!TryReadSettings(out settings))
            {
                return;
            }

            currentRunSettings = settings;
            if (!PrepareDataFileForRun(settings))
            {
                return;
            }

            ResetAppCalculations();
            observedForwardMeanVelocityMps = 0.0;
            runSamples.Clear();
            plotPanel.ClearSamples();
            dataRunStarted = false;
            waitingForStartResponse = true;
            simulationTickCount = 0;
            runStartUtc = DateTime.UtcNow;
            simulationMechanicalEnergyJ = 0.0;
            simulationElectricalEnergyJ = 0.0;
            simulationForwardMeanVelocityMps = 0.0;
            isSimulating = true;
            simulationTimer.Interval = settings.SampleMs;
            simulateButton.Text = "Parar sim";
            startButton.Enabled = false;
            videoOnlyButton.Enabled = false;
            videoTrackerButton.Enabled = false;
            videoPivButton.Enabled = false;
            applyConfigButton.Enabled = false;
            zeroButton.Enabled = false;
            simulationTimer.Start();
            AppendLog("Simulacion iniciada.");
        }

        private void SimulationTick()
        {
            if (!isSimulating || currentRunSettings == null)
            {
                return;
            }

            string line = BuildSimulationDataLine();
            HandleSerialLine(line);

            if (line.Contains(",DONE,") || line.Contains(",STOPPED,"))
            {
                FinishSimulationUi();
            }

            simulationTickCount++;
        }

        private void StopSimulationWithTerminalState(string terminalState)
        {
            if (!isSimulating || currentRunSettings == null)
            {
                return;
            }

            HandleSerialLine(BuildSimulationTerminalLine(terminalState));
            FinishSimulationUi();
        }

        private void FinishSimulationUi()
        {
            simulationTimer.Stop();
            isSimulating = false;
            simulateButton.Text = "Simular ensayo";
            startButton.Enabled = serialPort != null && serialPort.IsOpen;
            videoOnlyButton.Enabled = serialPort != null && serialPort.IsOpen && !videoPivWorkflowActive;
            videoTrackerButton.Enabled = serialPort != null && serialPort.IsOpen && !videoPivWorkflowActive;
            videoPivButton.Enabled = serialPort != null && serialPort.IsOpen && !videoPivWorkflowActive;
            applyConfigButton.Enabled = serialPort != null && serialPort.IsOpen;
            zeroButton.Enabled = serialPort != null && serialPort.IsOpen;
            simulateButton.Enabled = serialPort == null || !serialPort.IsOpen;
            AppendLog("Simulacion terminada.");
        }

        private string BuildSimulationDataLine()
        {
            RunSettings settings = currentRunSettings;
            double elapsedMs = simulationTickCount * settings.SampleMs;
            int startDelayMs = settings.StartDelayMs;
            int forwardMs = settings.ForwardMs;
            int pauseMs = settings.PauseMs;
            int returnMs = Math.Max(1200, (int)Math.Round(180.0 * Math.PI / 180.0 * PulleyRadiusM / Math.Max(settings.ReturnSpeedMps, 0.001) * 1000.0));
            int intervalMs = settings.IntervalMs;

            double remaining = elapsedMs;
            int rep = 1;
            string state = "DONE";
            double phaseMs = 0.0;

            for (rep = 1; rep <= settings.Repetitions; rep++)
            {
                if (remaining < startDelayMs)
                {
                    state = "START_DELAY";
                    phaseMs = remaining;
                    break;
                }
                remaining -= startDelayMs;

                if (remaining < forwardMs)
                {
                    state = "FORWARD";
                    phaseMs = remaining;
                    break;
                }
                remaining -= forwardMs;

                if (remaining < pauseMs)
                {
                    state = "PAUSE";
                    phaseMs = remaining;
                    break;
                }
                remaining -= pauseMs;

                if (remaining < returnMs)
                {
                    state = "RETURNING";
                    phaseMs = remaining;
                    break;
                }
                remaining -= returnMs;

                if (rep < settings.Repetitions)
                {
                    if (remaining < intervalMs)
                    {
                        state = "INTERVAL";
                        phaseMs = remaining;
                        break;
                    }
                    remaining -= intervalMs;
                }
            }

            if (rep > settings.Repetitions)
            {
                return BuildSimulationTerminalLine("DONE");
            }

            return BuildSimulationLine(elapsedMs, state, rep, settings.Repetitions, phaseMs, forwardMs, returnMs);
        }

        private string BuildSimulationTerminalLine(string terminalState)
        {
            RunSettings settings = currentRunSettings ?? new RunSettings { Repetitions = 1 };
            double elapsedMs = simulationTickCount * Math.Max(1, settings.SampleMs);
            return BuildSimulationLine(elapsedMs, terminalState, Math.Max(1, settings.Repetitions), Math.Max(1, settings.Repetitions), 0.0, Math.Max(1, settings.ForwardMs), 1500);
        }

        private string BuildSimulationLine(double elapsedMs, string state, int rep, int totalReps, double phaseMs, int forwardMs, int returnMs)
        {
            RunSettings settings = currentRunSettings;
            double angleDeg;
            double linearVelocity;
            double pwm;
            double voltageRatio = Clamp01(settings.MotorVoltageV / NominalSupplyVoltageV);
            double forwardSeconds = Math.Max(0.001, forwardMs / 1000.0);
            double forwardTargetVelocityMps = 0.240 * voltageRatio;
            double forwardTargetAngleDeg = forwardTargetVelocityMps * forwardSeconds / (Math.PI * PulleyDiameterM) * 360.0;
            double forwardMeanForTelemetry = 0.0;

            if (state == "FORWARD")
            {
                double f = Clamp01(phaseMs / Math.Max(1.0, forwardMs));
                angleDeg = forwardTargetAngleDeg * f;
                linearVelocity = forwardTargetVelocityMps;
                pwm = Math.Round(255.0 * voltageRatio);
            }
            else if (state == "RETURNING")
            {
                double f = Clamp01(phaseMs / Math.Max(1.0, returnMs));
                angleDeg = forwardTargetAngleDeg * (1.0 - f);
                linearVelocity = -settings.ReturnSpeedMps * (0.96 + 0.04 * Math.Sin(phaseMs / 180.0));
                pwm = 35.0 + 30.0 * Math.Abs(Math.Sin(phaseMs / 260.0));
                forwardMeanForTelemetry = simulationForwardMeanVelocityMps;
            }
            else
            {
                bool afterForward = state == "PAUSE";
                angleDeg = afterForward ? forwardTargetAngleDeg : 0.0;
                linearVelocity = 0.0;
                pwm = 0.0;
                forwardMeanForTelemetry = afterForward || state == "DONE" || state == "STOPPED" ? simulationForwardMeanVelocityMps : 0.0;
            }

            if (state == "PAUSE" || state == "RETURNING" || state == "DONE" || state == "STOPPED")
            {
                simulationForwardMeanVelocityMps = Math.Abs(forwardTargetAngleDeg / 360.0) * Math.PI * PulleyDiameterM / forwardSeconds;
                forwardMeanForTelemetry = simulationForwardMeanVelocityMps;
            }

            double rpm = linearVelocity * 60.0 / (2.0 * Math.PI * PulleyRadiusM);
            double currentRaw = 0.18 + Math.Abs(pwm) / 255.0 * 3.2 + 0.05 * Math.Sin(elapsedMs / 90.0);
            double currentFiltered = currentRaw * 0.92;
            double torque = settings.KMotor * Math.Max(Math.Abs(currentFiltered) - settings.CurrentReferenceA, 0.0);
            double omega = linearVelocity / PulleyRadiusM;
            double mechanicalPower = torque * Math.Abs(omega);
            double effectiveVoltage = NominalSupplyVoltageV * Math.Min(255.0, Math.Abs(pwm)) / 255.0;
            double electricalPower = effectiveVoltage * Math.Abs(currentFiltered);
            double efficiency = electricalPower > 0.05 ? 100.0 * mechanicalPower / electricalPower : 0.0;

            if (state == "FORWARD" || state == "PAUSE" || state == "RETURNING")
            {
                double dtSeconds = Math.Max(1, settings.SampleMs) / 1000.0;
                simulationMechanicalEnergyJ += mechanicalPower * dtSeconds;
                simulationElectricalEnergyJ += electricalPower * dtSeconds;
            }

            int raw = ((int)Math.Round((angleDeg % 360.0) / 360.0 * 4096.0)) & 4095;
            string[] columns =
            {
                "DATA",
                elapsedMs.ToString("0", CultureInfo.InvariantCulture),
                state,
                rep.ToString(CultureInfo.InvariantCulture),
                totalReps.ToString(CultureInfo.InvariantCulture),
                angleDeg.ToString("0.###", CultureInfo.InvariantCulture),
                linearVelocity.ToString("0.######", CultureInfo.InvariantCulture),
                rpm.ToString("0.###", CultureInfo.InvariantCulture),
                forwardMeanForTelemetry.ToString("0.######", CultureInfo.InvariantCulture),
                currentRaw.ToString("0.####", CultureInfo.InvariantCulture),
                currentFiltered.ToString("0.####", CultureInfo.InvariantCulture),
                torque.ToString("0.#####", CultureInfo.InvariantCulture),
                mechanicalPower.ToString("0.#####", CultureInfo.InvariantCulture),
                simulationMechanicalEnergyJ.ToString("0.#####", CultureInfo.InvariantCulture),
                effectiveVoltage.ToString("0.###", CultureInfo.InvariantCulture),
                electricalPower.ToString("0.#####", CultureInfo.InvariantCulture),
                simulationElectricalEnergyJ.ToString("0.#####", CultureInfo.InvariantCulture),
                efficiency.ToString("0.###", CultureInfo.InvariantCulture),
                pwm.ToString("0", CultureInfo.InvariantCulture),
                "0",
                raw.ToString(CultureInfo.InvariantCulture),
                "1",
            };
            return string.Join(",", columns);
        }

        private static double Clamp01(double value)
        {
            if (value < 0.0)
            {
                return 0.0;
            }
            if (value > 1.0)
            {
                return 1.0;
            }
            return value;
        }

        private bool TryReadSettings(out RunSettings settings)
        {
            settings = new RunSettings();
            settings.ExperimentName = SanitizeBaseFileName(experimentNameTextBox.Text);
            settings.WaterDepthText = (waterDepthTextBox.Text ?? string.Empty).Trim();

            if (!ReadDouble(kTextBox, "K motor", 0.0, 1000.0, out settings.KMotor) ||
                !ReadDouble(irefTextBox, "Iref", 0.0, 1000.0, out settings.CurrentReferenceA) ||
                !ReadDouble(voltageTextBox, "Voltaje de avance", 0.0, NominalSupplyVoltageV, out settings.MotorVoltageV) ||
                !ReadInt(startDelayMsTextBox, "Delay de inicio", 0, 60000, out settings.StartDelayMs) ||
                !ReadInt(forwardMsTextBox, "Tiempo de avance", 10, 10000, out settings.ForwardMs) ||
                !ReadInt(pauseMsTextBox, "Pausa antes del retorno", 0, 10000, out settings.PauseMs) ||
                !ReadDouble(sampleHzTextBox, "Frecuencia de muestreo", 1.0, 1000.0, out settings.SampleFrequencyHz) ||
                !ReadDouble(returnSpeedTextBox, "Velocidad de retorno", 0.001, 1.0, out settings.ReturnSpeedMps) ||
                !ReadDouble(toleranceTextBox, "Tolerancia cero", 0.05, 20.0, out settings.ToleranceDeg) ||
                !ReadDouble(filterAlphaTextBox, "Filtro alpha", 0.01, 1.0, out settings.FilterAlpha) ||
                !ReadDouble(velocityAlphaTextBox, "Filtro vel", 0.01, 1.0, out settings.VelocityFilterAlpha) ||
                !ReadDouble(pidKpTextBox, "PID Kp", 0.0, 1000.0, out settings.PidKp) ||
                !ReadDouble(pidKiTextBox, "PID Ki", 0.0, 1000.0, out settings.PidKi) ||
                !ReadDouble(pidKdTextBox, "PID Kd", 0.0, 1000.0, out settings.PidKd))
            {
                return false;
            }

            settings.SampleUs = Math.Max(1000, (int)Math.Round(1000000.0 / settings.SampleFrequencyHz));
            settings.SampleMs = Math.Max(1, (int)Math.Round(settings.SampleUs / 1000.0));
            settings.BinaryTelemetry = binaryTelemetryCheckBox.Checked;
            settings.Repetitions = 1;
            settings.IntervalSeconds = 0.0;
            settings.IntervalMs = 0;
            return true;
        }

        private bool ReadDouble(TextBox box, string name, double min, double max, out double value)
        {
            if (!TryParseUserNumber(box.Text, out value) || value < min || value > max)
            {
                MessageBox.Show(this, name + " debe estar entre " + min.ToString(CultureInfo.InvariantCulture) + " y " + max.ToString(CultureInfo.InvariantCulture) + ".", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                box.Focus();
                return false;
            }
            return true;
        }

        private bool ReadInt(TextBox box, string name, int min, int max, out int value)
        {
            double parsed;
            if (!TryParseUserNumber(box.Text, out parsed))
            {
                value = 0;
                MessageBox.Show(this, name + " debe ser numerico.", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                box.Focus();
                return false;
            }

            value = (int)Math.Round(parsed);
            if (value < min || value > max)
            {
                MessageBox.Show(this, name + " debe estar entre " + min + " y " + max + ".", "Parametro invalido", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                box.Focus();
                return false;
            }
            return true;
        }

        private void SendConfigCommands(RunSettings settings)
        {
            SendCommand("SETK," + Format(settings.KMotor));
            SendCommand("SETIREF," + Format(settings.CurrentReferenceA));
            SendCommand("SETVOLT," + Format(settings.MotorVoltageV));
            SendCommand("SETSTARTDELAYMS," + settings.StartDelayMs.ToString(CultureInfo.InvariantCulture));
            SendCommand("SETFWDMS," + settings.ForwardMs.ToString(CultureInfo.InvariantCulture));
            SendCommand("SETPAUSEMS," + settings.PauseMs.ToString(CultureInfo.InvariantCulture));
            SendCommand("SETSAMPLEUS," + settings.SampleUs.ToString(CultureInfo.InvariantCulture));
            SendCommand("SETRETVEL," + Format(settings.ReturnSpeedMps));
            SendCommand("SETTOLDEG," + Format(settings.ToleranceDeg));
            SendCommand("SETFILTER," + Format(settings.FilterAlpha));
            SendCommand("SETPID," + Format(settings.PidKp) + "," + Format(settings.PidKi) + "," + Format(settings.PidKd));
            SendCommand("SETREPS,1");
            SendCommand("SETGAPMS,0");
            SendCommand("SETBINARY," + (settings.BinaryTelemetry ? "1" : "0"));
        }

        private bool PrepareDataFileForRun(RunSettings settings)
        {
            CloseDataFile("nuevo ensayo");
            try
            {
                string rootDataDirectory = GetRootDataDirectory();
                Directory.CreateDirectory(rootDataDirectory);

                string runDirectory = Path.Combine(rootDataDirectory, settings.ExperimentName);
                string runBaseName = settings.ExperimentName;
                if (Directory.Exists(runDirectory) || File.Exists(runDirectory))
                {
                    runBaseName = settings.ExperimentName + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
                    runDirectory = Path.Combine(rootDataDirectory, runBaseName);
                }

                Directory.CreateDirectory(runDirectory);

                string fileName = runBaseName + ".txt";
                string filePath = Path.Combine(runDirectory, fileName);
                dataWriter = new StreamWriter(filePath, false, Encoding.UTF8);
                currentDataFilePath = filePath;
                WriteHeader(settings, Path.GetFileName(filePath));
                AppendLog("TXT abierto: " + filePath);
                return true;
            }
            catch (Exception ex)
            {
                dataWriter = null;
                currentDataFilePath = null;
                MessageBox.Show(this, ex.Message, "No se pudo crear el TXT", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private string GetRootDataDirectory()
        {
            string projectRootCandidate = Path.GetFullPath(Path.Combine(Application.StartupPath, "..", "..", "..", ".."));
            string projectDataDirectory = Path.Combine(projectRootCandidate, "data_de_ensayos");
            string softwareDirectory = Path.Combine(projectRootCandidate, "software_canal_de_olas");

            if (Directory.Exists(projectDataDirectory) || Directory.Exists(softwareDirectory))
            {
                return projectDataDirectory;
            }

            return Path.Combine(Application.StartupPath, "data");
        }

        private void WriteHeader(RunSettings settings, string fileName)
        {
            dataWriter.WriteLine("# Control canal de olas");
            dataWriter.WriteLine("# Nombre ensayo: " + settings.ExperimentName);
            dataWriter.WriteLine("# Fecha local: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            dataWriter.WriteLine("# Archivo: " + fileName);
            dataWriter.WriteLine("# Profundidad agua: " + settings.WaterDepthText);
            dataWriter.WriteLine("# K_motor_Nm_por_A: " + Format(settings.KMotor));
            dataWriter.WriteLine("# Iref_A: " + Format(settings.CurrentReferenceA));
            dataWriter.WriteLine("# Voltaje_avance_objetivo_V: " + Format(settings.MotorVoltageV));
            dataWriter.WriteLine("# Voltaje_alimentacion_nominal_V: " + Format(NominalSupplyVoltageV));
            dataWriter.WriteLine("# Voltaje_efectivo_V: Voltaje_alimentacion_nominal_V * abs(PWM) / 255");
            dataWriter.WriteLine("# Delay_inicio_ms: " + settings.StartDelayMs.ToString(CultureInfo.InvariantCulture));
            dataWriter.WriteLine("# Tiempo_avance_ms: " + settings.ForwardMs.ToString(CultureInfo.InvariantCulture));
            dataWriter.WriteLine("# Pausa_antes_retorno_ms: " + settings.PauseMs.ToString(CultureInfo.InvariantCulture));
            dataWriter.WriteLine("# Frecuencia_muestreo_Hz: " + Format(settings.SampleFrequencyHz));
            dataWriter.WriteLine("# Periodo_muestreo_us: " + settings.SampleUs.ToString(CultureInfo.InvariantCulture));
            dataWriter.WriteLine("# Periodo_muestreo_ms: " + settings.SampleMs.ToString(CultureInfo.InvariantCulture));
            dataWriter.WriteLine("# Telemetria_binaria: " + (settings.BinaryTelemetry ? "1" : "0"));
            dataWriter.WriteLine("# Velocidad_retorno_m_s: " + Format(settings.ReturnSpeedMps));
            dataWriter.WriteLine("# Tolerancia_cero_deg: " + Format(settings.ToleranceDeg));
            dataWriter.WriteLine("# Filtro_corriente_alpha: " + Format(settings.FilterAlpha));
            dataWriter.WriteLine("# Filtro_velocidad_alpha: " + Format(settings.VelocityFilterAlpha));
            dataWriter.WriteLine("# PID_Kp: " + Format(settings.PidKp));
            dataWriter.WriteLine("# PID_Ki: " + Format(settings.PidKi));
            dataWriter.WriteLine("# PID_Kd: " + Format(settings.PidKd));
            dataWriter.WriteLine("# Repeticiones: 1");
            dataWriter.WriteLine("# Intervalo_entre_olas_s: 0");
            dataWriter.WriteLine("timestamp_local\tms\tdt_ms\tsample_index\toverruns\tstate\trepeticion\trepeticiones\tposicion_deg\tvelocidad_lineal_cm_s\trpm\tvelocidad_media_avance_cm_s\tcorriente_raw_a\tcorriente_filtrada_a\ttorque_nm\tpotencia_mecanica_w\tenergia_mecanica_j\tvoltaje_efectivo_v\tpotencia_electrica_w\tenergia_electrica_j\teficiencia_pct\tpwm\tvueltas\traw_as5600\tencoder_ok");
            dataWriter.Flush();
        }

        private void WriteDataSample(DataSample sample)
        {
            lock (dataWriterSync)
            {
                if (dataWriter == null)
                {
                    return;
                }

                string[] columns =
                {
                    sample.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture),
                    sample.ElapsedMs.ToString("0.###", CultureInfo.InvariantCulture),
                    sample.DtMs > 0.0 ? sample.DtMs.ToString("0.###", CultureInfo.InvariantCulture) : "",
                    sample.SampleIndex >= 0 ? sample.SampleIndex.ToString(CultureInfo.InvariantCulture) : "",
                    sample.OverrunCount.ToString(CultureInfo.InvariantCulture),
                    sample.State,
                    sample.Repetition.ToString(CultureInfo.InvariantCulture),
                    sample.TotalRepetitions.ToString(CultureInfo.InvariantCulture),
                    sample.AngleDeg.ToString("0.###", CultureInfo.InvariantCulture),
                    (sample.LinearVelocityMps * CmPerMeter).ToString("0.###", CultureInfo.InvariantCulture),
                    sample.Rpm.ToString("0.###", CultureInfo.InvariantCulture),
                    (sample.ForwardMeanLinearVelocityMps * CmPerMeter).ToString("0.###", CultureInfo.InvariantCulture),
                    sample.CurrentRawA.ToString("0.####", CultureInfo.InvariantCulture),
                    sample.CurrentA.ToString("0.####", CultureInfo.InvariantCulture),
                    sample.TorqueNm.ToString("0.#####", CultureInfo.InvariantCulture),
                    sample.MechanicalPowerW.ToString("0.#####", CultureInfo.InvariantCulture),
                    sample.MechanicalEnergyJ.ToString("0.#####", CultureInfo.InvariantCulture),
                    sample.EffectiveVoltageV.ToString("0.###", CultureInfo.InvariantCulture),
                    sample.ElectricalPowerW.ToString("0.#####", CultureInfo.InvariantCulture),
                    sample.ElectricalEnergyJ.ToString("0.#####", CultureInfo.InvariantCulture),
                    sample.EfficiencyPct.ToString("0.###", CultureInfo.InvariantCulture),
                    sample.Pwm.ToString("0", CultureInfo.InvariantCulture),
                    sample.Turns,
                    sample.RawAs5600,
                    sample.EncoderOk,
                };

                dataWriter.WriteLine(string.Join("\t", columns));
            }
        }

        private void CloseDataFile(string reason)
        {
            lock (dataWriterSync)
            {
                if (dataWriter == null)
                {
                    return;
                }

                string savedPath = currentDataFilePath;
                List<DataSample> graphSamples = new List<DataSample>(runSamples);
                try
                {
                    dataWriter.WriteLine("# Cierre: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " - " + reason);
                    dataWriter.WriteLine("# Velocidad_media_avance_resumen_cm_s: " + (observedForwardMeanVelocityMps * CmPerMeter).ToString("0.###", CultureInfo.InvariantCulture));
                    dataWriter.Flush();
                    dataWriter.Close();
                    AppendLog("TXT guardado: " + savedPath);
                    GenerateGraphsAsync(savedPath, graphSamples);
                }
                catch (Exception ex)
                {
                    AppendLog("Error cerrando TXT: " + ex.Message);
                }
                finally
                {
                    dataWriter = null;
                    currentDataFilePath = null;
                    dataRunStarted = false;
                    waitingForStartResponse = false;
                }
            }
        }

        private void GenerateGraphsAsync(string txtPath, List<DataSample> samples)
        {
            if (string.IsNullOrEmpty(txtPath))
            {
                return;
            }

            if (samples.Count == 0)
            {
                AppendLog("Graficos omitidos: no hay muestras guardadas.");
                return;
            }

            AppendLog("Generando graficos en segundo plano con " + samples.Count.ToString(CultureInfo.InvariantCulture) + " muestras...");
            var worker = new System.Threading.Thread(() => GenerateGraphs(txtPath, samples));
            worker.IsBackground = true;
            worker.Start();
        }

        private void GenerateGraphs(string txtPath, List<DataSample> samples)
        {
            if (samples.Count == 0 || string.IsNullOrEmpty(txtPath))
            {
                return;
            }

            try
            {
                string basePath = Path.Combine(Path.GetDirectoryName(txtPath), Path.GetFileNameWithoutExtension(txtPath));
                SaveLineChart(basePath + "_posicion.png", samples, "Posicion angular", "deg",
                    new SeriesData("Posicion", Color.FromArgb(30, 104, 176), samples.Select(s => s.AngleDeg).ToList()));
                SaveLineChart(basePath + "_velocidad.png", samples, "Velocidad lineal", "cm/s",
                    new SeriesData("Vel lineal", Color.FromArgb(29, 126, 88), samples.Select(s => s.LinearVelocityMps * CmPerMeter).ToList()));
                SaveLineChart(basePath + "_corriente.png", samples, "Corriente filtrada", "A",
                    new SeriesData("Corriente", Color.FromArgb(184, 92, 31), samples.Select(s => s.CurrentA).ToList()));
                SaveLineChart(basePath + "_voltaje_efectivo.png", samples, "Voltaje efectivo PWM", "V",
                    new SeriesData("V efectivo", Color.FromArgb(34, 139, 94), samples.Select(s => s.EffectiveVoltageV).ToList()));
                SaveLineChart(basePath + "_torque.png", samples, "Torque estimado", "N*m",
                    new SeriesData("Torque", Color.FromArgb(107, 80, 52), samples.Select(s => s.TorqueNm).ToList()));
                SaveLineChart(basePath + "_potencias.png", samples, "Potencias", "W",
                    new SeriesData("Mecanica", Color.FromArgb(125, 73, 166), samples.Select(s => s.MechanicalPowerW).ToList()),
                    new SeriesData("Electrica", Color.FromArgb(197, 69, 90), samples.Select(s => s.ElectricalPowerW).ToList()));
                SaveLineChart(basePath + "_energias.png", samples, "Energias", "J",
                    new SeriesData("Mecanica", Color.FromArgb(77, 96, 116), samples.Select(s => s.MechanicalEnergyJ).ToList()),
                    new SeriesData("Electrica", Color.FromArgb(54, 125, 134), samples.Select(s => s.ElectricalEnergyJ).ToList()));
                SaveLineChart(basePath + "_eficiencia.png", samples, "Eficiencia estimada", "%",
                    new SeriesData("Eficiencia", Color.FromArgb(95, 92, 173), samples.Select(s => s.EfficiencyPct).ToList()));
                AppendLogFromWorker("Graficos guardados junto al TXT.");
            }
            catch (Exception ex)
            {
                AppendLogFromWorker("No se pudieron generar graficos: " + ex.Message);
            }
        }

        private void SaveLineChart(string path, List<DataSample> samples, string title, string yLabel, params SeriesData[] series)
        {
            const int width = 1100;
            const int height = 620;
            const int gridDivisions = 10;
            Rectangle plot = new Rectangle(80, 70, width - 130, height - 135);

            List<double> xValues = samples.Select(s => s.ElapsedMs / 1000.0).ToList();
            double minX = 0.0;
            double maxX = xValues.Max();
            if (maxX < 1e-9)
            {
                maxX = 1.0;
            }

            double minY = series.SelectMany(s => s.Values).Min();
            double maxY = series.SelectMany(s => s.Values).Max();
            if (Math.Abs(maxY - minY) < 1e-9)
            {
                maxY += 1.0;
                minY -= 1.0;
            }

            double margin = (maxY - minY) * 0.08;
            minY -= margin;
            maxY += margin;

            using (var bitmap = new Bitmap(width, height))
            using (var g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.White);

                using (var titleFont = new Font("Segoe UI", 18F, FontStyle.Bold))
                using (var labelFont = new Font("Segoe UI", 10F))
                using (var axisPen = new Pen(Color.FromArgb(55, 65, 76), 1.2f))
                using (var gridPen = new Pen(Color.FromArgb(228, 234, 241), 1.0f))
                using (var textBrush = new SolidBrush(Color.FromArgb(40, 50, 61)))
                {
                    g.DrawString(title, titleFont, textBrush, 28, 20);
                    for (int i = 0; i <= gridDivisions; i++)
                    {
                        int y = plot.Bottom - i * plot.Height / gridDivisions;
                        g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                        double yValue = minY + i * (maxY - minY) / gridDivisions;
                        g.DrawString(yValue.ToString("0.###", CultureInfo.InvariantCulture), labelFont, textBrush, 10, y - 8);
                    }

                    for (int i = 0; i <= gridDivisions; i++)
                    {
                        int x = plot.Left + i * plot.Width / gridDivisions;
                        g.DrawLine(gridPen, x, plot.Top, x, plot.Bottom);
                        double xValue = minX + i * (maxX - minX) / gridDivisions;
                        g.DrawString(xValue.ToString("0.##", CultureInfo.InvariantCulture), labelFont, textBrush, x - 14, plot.Bottom + 10);
                    }

                    g.DrawRectangle(axisPen, plot);
                    g.DrawString("Tiempo (s)", labelFont, textBrush, plot.Left + plot.Width / 2 - 34, height - 34);
                    g.DrawString(yLabel, labelFont, textBrush, 18, 48);

                    int legendX = plot.Left;
                    int legendY = plot.Bottom + 38;
                    foreach (SeriesData item in series)
                    {
                        using (var brush = new SolidBrush(item.Color))
                        {
                            g.FillRectangle(brush, legendX, legendY + 6, 22, 5);
                        }
                        g.DrawString(item.Name, labelFont, textBrush, legendX + 30, legendY);
                        legendX += 150;
                    }
                }

                foreach (SeriesData item in series)
                {
                    PointF[] points = new PointF[item.Values.Count];
                    for (int i = 0; i < item.Values.Count; i++)
                    {
                        float x = plot.Left + (float)((xValues[i] - minX) / (maxX - minX) * plot.Width);
                        float y = plot.Bottom - (float)((item.Values[i] - minY) / (maxY - minY) * plot.Height);
                        points[i] = new PointF(x, y);
                    }

                    using (var pen = new Pen(item.Color, 2.0f))
                    {
                        if (points.Length >= 2)
                        {
                            g.DrawLines(pen, points);
                        }
                        else if (points.Length == 1)
                        {
                            using (var brush = new SolidBrush(item.Color))
                            {
                                g.FillEllipse(brush, points[0].X - 3, points[0].Y - 3, 6, 6);
                            }
                        }
                    }
                }

                bitmap.Save(path, ImageFormat.Png);
            }
        }

        private void SendCommand(string command)
        {
            try
            {
                lock (serialWriteSync)
                {
                    if (serialPort == null || !serialPort.IsOpen)
                    {
                        AppendLog("Sin conexion.");
                        return;
                    }

                    serialPort.Write(command + "\n");
                }
                AppendLog("> " + command);
            }
            catch (Exception ex)
            {
                AppendLog("No se pudo enviar: " + ex.Message);
            }
        }

        private void AppendLog(string text)
        {
            if (IsDisposed)
            {
                return;
            }

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(new Action(() => AppendLog(text)));
                }
                catch (InvalidOperationException)
                {
                }

                return;
            }

            logTextBox.AppendText(DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "  " + text + Environment.NewLine);
            logLineCount++;
            TrimLogIfNeeded();
        }

        private void TrimLogIfNeeded()
        {
            if (logLineCount <= MaxLogLines + 80)
            {
                return;
            }

            string[] lines = logTextBox.Lines;
            if (lines.Length <= MaxLogLines)
            {
                logLineCount = lines.Length;
                return;
            }

            string[] keptLines = lines.Skip(lines.Length - MaxLogLines).ToArray();
            logTextBox.Lines = keptLines;
            logTextBox.SelectionStart = logTextBox.TextLength;
            logTextBox.ScrollToCaret();
            logLineCount = keptLines.Length;
        }

        private void ResetAppCalculations()
        {
            appCurrentInitialized = false;
            appVelocityInitialized = false;
            appFilteredCurrentA = 0.0;
            appFilteredLinearVelocityMps = 0.0;
            appMechanicalEnergyJ = 0.0;
            appElectricalEnergyJ = 0.0;
            appForwardMeanLinearVelocityMps = 0.0;
            appForwardTracking = false;
            appForwardStartPositionCounts = 0;
            appForwardLastPositionCounts = 0;
            lastRawElapsedUs = double.NaN;
            runElapsedOriginUs = double.NaN;
            lastRawPositionCounts = 0;
            lastSampleIndex = -1;
            lastVisualUpdateUtc = DateTime.MinValue;
        }

        private static double ReadDoubleOrDefault(TextBox box, double fallback)
        {
            double value;
            return TryParseUserNumber(box.Text, out value) ? value : fallback;
        }

        private static string SanitizeBaseFileName(string requestedName)
        {
            string fileName = (requestedName ?? string.Empty).Trim();
            if (fileName.Length == 0)
            {
                fileName = "ensayo_olas";
            }

            foreach (char invalidChar in Path.GetInvalidFileNameChars())
            {
                fileName = fileName.Replace(invalidChar, '_');
            }

            fileName = Path.GetFileNameWithoutExtension(fileName);
            return fileName.Length == 0 ? "ensayo_olas" : fileName;
        }

        private static bool IsActiveRunState(string state)
        {
            return string.Equals(state, "START_DELAY", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(state, "FORWARD", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(state, "PAUSE", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(state, "RETURNING", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(state, "INTERVAL", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsTerminalState(string state)
        {
            return string.Equals(state, "DONE", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(state, "STOPPED", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(state, "ERROR", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsIgnorablePreStartTerminalState(string state)
        {
            return string.Equals(state, "DONE", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(state, "STOPPED", StringComparison.OrdinalIgnoreCase);
        }

        private static string ParseStateToken(string token)
        {
            int stateId;
            if (!TryParseInt(token, out stateId))
            {
                return token;
            }

            switch (stateId)
            {
                case 0: return "IDLE";
                case 1: return "START_DELAY";
                case 2: return "FORWARD";
                case 3: return "PAUSE";
                case 4: return "RETURNING";
                case 5: return "INTERVAL";
                case 6: return "DONE";
                case 7: return "STOPPED";
                case 8: return "ERROR";
                default: return token;
            }
        }

        private static string Format(double value)
        {
            return value.ToString("0.######", CultureInfo.InvariantCulture);
        }

        private static bool TryParseInvariant(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryParseInt(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryParseUserNumber(string text, out double value)
        {
            string normalized = (text ?? string.Empty).Trim().Replace(',', '.');
            return double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static ushort ReadUInt16Le(byte[] buffer, int offset)
        {
            return (ushort)(buffer[offset] | (buffer[offset + 1] << 8));
        }

        private static short ReadInt16Le(byte[] buffer, int offset)
        {
            return unchecked((short)ReadUInt16Le(buffer, offset));
        }

        private static uint ReadUInt32Le(byte[] buffer, int offset)
        {
            return (uint)(buffer[offset] |
                         (buffer[offset + 1] << 8) |
                         (buffer[offset + 2] << 16) |
                         (buffer[offset + 3] << 24));
        }

        private static int ReadInt32Le(byte[] buffer, int offset)
        {
            return unchecked((int)ReadUInt32Le(buffer, offset));
        }

        private static int CountsToWholeTurns(long positionCounts)
        {
            return positionCounts >= 0
                ? (int)(positionCounts / 4096L)
                : -(int)((-positionCounts) / 4096L);
        }

    }

    internal sealed class RunSettings
    {
        public string ExperimentName;
        public string WaterDepthText;
        public double KMotor;
        public double CurrentReferenceA;
        public double MotorVoltageV;
        public int StartDelayMs;
        public int ForwardMs;
        public int PauseMs;
        public double SampleFrequencyHz;
        public int SampleUs;
        public int SampleMs;
        public bool BinaryTelemetry;
        public double ReturnSpeedMps;
        public double ToleranceDeg;
        public double FilterAlpha;
        public double VelocityFilterAlpha;
        public double PidKp;
        public double PidKi;
        public double PidKd;
        public int Repetitions;
        public double IntervalSeconds;
        public int IntervalMs;
    }

    internal sealed class CameraWorkflowSettings
    {
        public string AdbPath;
        public int FocusX;
        public int FocusY;
        public int SwipeStartX;
        public int SwipeStartY;
        public int SwipeEndX;
        public int SwipeEndY;
        public int RecordX;
        public int RecordY;
        public int FocusDelayMs;
        public int DurationSeconds;
        public bool RunPiv;
        public bool RunWaveTracker;
        public double PivFps;
        public double PivPixelsPerMeter;
        public int PivRoiX;
        public int PivRoiY;
        public int PivRoiWidth;
        public int PivRoiHeight;
        public int PivWindowSize;
        public int PivOverlap;
        public int PivSearchRadius;
        public int PivFrameStep;
        public double PivSig2NoiseThreshold;
        public double PivMedianThreshold;
        public string RunBaseName;
        public string VideoDirectory;
        public string PivOutputDirectory;
        public string WaveTrackerOutputDirectory;
    }

    internal sealed class ProcessResult
    {
        public int ExitCode;
        public string StdOut;
        public string StdErr;
    }

    internal sealed class DataSample
    {
        public DateTime Timestamp;
        public double ElapsedMs;
        public double DtMs;
        public string State;
        public int Repetition;
        public int TotalRepetitions;
        public double AngleDeg;
        public double LinearVelocityMps;
        public double Rpm;
        public double ForwardMeanLinearVelocityMps;
        public double CurrentRawA;
        public double CurrentA;
        public double TorqueNm;
        public double MechanicalPowerW;
        public double MechanicalEnergyJ;
        public double EffectiveVoltageV;
        public double ElectricalPowerW;
        public double ElectricalEnergyJ;
        public double EfficiencyPct;
        public double Pwm;
        public string Turns;
        public string RawAs5600;
        public string EncoderOk;
        public int SampleIndex = -1;
        public int OverrunCount;
    }

    internal sealed class SeriesData
    {
        public SeriesData(string name, Color color, List<double> values)
        {
            Name = name;
            Color = color;
            Values = values;
        }

        public string Name { get; private set; }
        public Color Color { get; private set; }
        public List<double> Values { get; private set; }
    }

    internal sealed class MetricTile : Panel
    {
        private readonly Label titleLabel = new Label();
        private readonly Label valueLabel = new Label();
        private readonly Label unitLabel = new Label();
        private readonly float baseValueFontSize = 16F;
        private readonly float baseTitleFontSize = 8.5F;
        private string currentText = "--";
        private bool fittingText;

        public MetricTile(string title, string unit)
        {
            Dock = DockStyle.Fill;
            Margin = new Padding(4);
            Padding = new Padding(8, 6, 8, 6);
            BackColor = Color.White;
            BorderStyle = BorderStyle.FixedSingle;

            titleLabel.Text = title;
            titleLabel.Dock = DockStyle.Top;
            titleLabel.Height = 22;
            titleLabel.Font = new Font("Segoe UI", baseTitleFontSize, FontStyle.Regular);
            titleLabel.ForeColor = Color.FromArgb(69, 82, 96);
            titleLabel.TextAlign = ContentAlignment.MiddleLeft;
            titleLabel.AutoEllipsis = true;
            titleLabel.UseMnemonic = false;

            valueLabel.Text = "--";
            valueLabel.Dock = DockStyle.Fill;
            valueLabel.Font = new Font("Segoe UI", baseValueFontSize, FontStyle.Bold);
            valueLabel.ForeColor = Color.FromArgb(20, 31, 45);
            valueLabel.TextAlign = ContentAlignment.MiddleCenter;
            valueLabel.AutoEllipsis = false;
            valueLabel.UseMnemonic = false;

            unitLabel.Text = unit;
            unitLabel.Dock = DockStyle.Bottom;
            unitLabel.Height = 18;
            unitLabel.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            unitLabel.ForeColor = Color.FromArgb(69, 82, 96);
            unitLabel.TextAlign = ContentAlignment.MiddleCenter;
            unitLabel.AutoEllipsis = true;
            unitLabel.UseMnemonic = false;

            Controls.Add(valueLabel);
            Controls.Add(unitLabel);
            Controls.Add(titleLabel);

            Resize += (sender, args) => FitValueText();
            valueLabel.Resize += (sender, args) => FitValueText();
            titleLabel.Resize += (sender, args) => FitTitleText();
        }

        public void SetValue(double value, string format)
        {
            SetText(value.ToString(format, CultureInfo.InvariantCulture));
        }

        private void SetText(string text)
        {
            currentText = text;
            valueLabel.Text = text;
            FitValueText();
        }

        private void FitTitleText()
        {
            float size = baseTitleFontSize;
            int availableWidth = Math.Max(30, titleLabel.Width - 4);
            while (size > 7F)
            {
                using (var testFont = new Font("Segoe UI", size, FontStyle.Regular))
                {
                    Size measured = TextRenderer.MeasureText(
                        titleLabel.Text,
                        testFont,
                        new Size(int.MaxValue, int.MaxValue),
                        TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                    if (measured.Width <= availableWidth)
                    {
                        break;
                    }
                }

                size -= 0.5F;
            }

            if (Math.Abs(titleLabel.Font.Size - size) > 0.05F)
            {
                Font oldFont = titleLabel.Font;
                titleLabel.Font = new Font("Segoe UI", size, FontStyle.Regular);
                oldFont.Dispose();
            }
        }

        private void FitValueText()
        {
            if (fittingText)
            {
                return;
            }

            fittingText = true;
            float size = baseValueFontSize;
            try
            {
                int availableWidth = Math.Max(36, valueLabel.Width - 8);
                int availableHeight = Math.Max(20, valueLabel.Height - 6);
                while (size > 7F)
                {
                    using (var testFont = new Font("Segoe UI", size, FontStyle.Bold))
                    {
                        Size measured = TextRenderer.MeasureText(
                            currentText,
                            testFont,
                            new Size(int.MaxValue, int.MaxValue),
                            TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
                        if (measured.Width <= availableWidth && measured.Height <= availableHeight)
                        {
                            break;
                        }
                    }

                    size -= 0.5F;
                }

                if (Math.Abs(valueLabel.Font.Size - size) > 0.05F)
                {
                    Font oldFont = valueLabel.Font;
                    valueLabel.Font = new Font("Segoe UI", size, FontStyle.Bold);
                    oldFont.Dispose();
                }
            }
            finally
            {
                fittingText = false;
            }
        }

        protected override void OnResize(EventArgs eventargs)
        {
            base.OnResize(eventargs);
            FitTitleText();
            FitValueText();
        }
    }

    internal sealed class PlotPanel : Control
    {
        private const int MaxSamples = 500;
        private readonly List<double> angleValues = new List<double>();
        private readonly List<double> currentScaledValues = new List<double>();
        private readonly List<double> voltageValues = new List<double>();

        public PlotPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
            Margin = new Padding(4);
        }

        public void ClearSamples()
        {
            angleValues.Clear();
            currentScaledValues.Clear();
            voltageValues.Clear();
            Invalidate();
        }

        public void AddSample(DataSample sample)
        {
            angleValues.Add(sample.AngleDeg);
            currentScaledValues.Add(sample.CurrentA * 3.0);
            voltageValues.Add(sample.EffectiveVoltageV);
            if (angleValues.Count > MaxSamples)
            {
                angleValues.RemoveAt(0);
                currentScaledValues.RemoveAt(0);
                voltageValues.RemoveAt(0);
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Rectangle bounds = ClientRectangle;
            bounds.Inflate(-12, -12);
            using (var borderPen = new Pen(Color.FromArgb(210, 218, 226)))
            {
                g.DrawRectangle(borderPen, bounds);
            }

            Rectangle plot = new Rectangle(
                bounds.Left + 58,
                bounds.Top + 30,
                Math.Max(40, bounds.Width - 116),
                Math.Max(40, bounds.Height - 60));
            if (plot.Width <= 20 || plot.Height <= 20)
            {
                return;
            }

            using (var gridPen = new Pen(Color.FromArgb(232, 237, 242)))
            {
                for (int i = 1; i < 5; i++)
                {
                    int y = plot.Top + i * plot.Height / 5;
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                }
            }

            DrawLegend(g, bounds);

            if (angleValues.Count < 2)
            {
                using (var brush = new SolidBrush(Color.FromArgb(90, 104, 118)))
                {
                    g.DrawString("Esperando datos del Arduino", Font, brush, plot.Left + 8, plot.Top + 8);
                }
                return;
            }

            const double angleMin = 0.0;
            const double angleMax = 800.0;
            const double rightMin = 0.0;
            const double rightMax = 12.0;

            DrawAxisScale(g, plot, angleMin, angleMax, true, "deg", Color.FromArgb(30, 104, 176));
            DrawAxisScale(g, plot, rightMin, rightMax, false, "V | A*3", Color.FromArgb(184, 92, 31));

            DrawSeries(g, plot, angleValues, Color.FromArgb(30, 104, 176), angleMin, angleMax);
            DrawSeries(g, plot, currentScaledValues, Color.FromArgb(184, 92, 31), rightMin, rightMax);
            DrawSeries(g, plot, voltageValues, Color.FromArgb(34, 139, 94), rightMin, rightMax);
        }

        private void DrawLegend(Graphics g, Rectangle bounds)
        {
            var items = new[]
            {
                Tuple.Create("Angulo 0-800 deg", Color.FromArgb(30, 104, 176)),
                Tuple.Create("Corriente 0-4 A", Color.FromArgb(184, 92, 31)),
                Tuple.Create("V efectivo 0-12 V", Color.FromArgb(34, 139, 94)),
            };

            int x = bounds.Left + 16;
            int y = bounds.Bottom - 24;
            foreach (var item in items)
            {
                using (var brush = new SolidBrush(item.Item2))
                {
                    g.FillRectangle(brush, x, y + 5, 18, 4);
                }
                using (var textBrush = new SolidBrush(Color.FromArgb(62, 74, 88)))
                {
                    g.DrawString(item.Item1, Font, textBrush, x + 24, y);
                }
                x += 106;
            }
        }

        private static void DrawAxisScale(Graphics g, Rectangle plot, double min, double max, bool leftSide, string unit, Color color)
        {
            using (var textBrush = new SolidBrush(color))
            {
                for (int i = 0; i <= 5; i++)
                {
                    int y = plot.Bottom - i * plot.Height / 5;
                    double value = min + i * (max - min) / 5.0;
                    string text = value.ToString("0.##", CultureInfo.InvariantCulture);
                    SizeF size = g.MeasureString(text, SystemFonts.DefaultFont);
                    float x = leftSide ? plot.Left - size.Width - 8 : plot.Right + 8;
                    g.DrawString(text, SystemFonts.DefaultFont, textBrush, x, y - size.Height / 2.0f);
                }

                string unitText = leftSide ? "Ang (" + unit + ")" : "I (" + unit + ")";
                SizeF unitSize = g.MeasureString(unitText, SystemFonts.DefaultFont);
                float unitX = leftSide ? plot.Left - unitSize.Width - 8 : plot.Right + 8;
                g.DrawString(unitText, SystemFonts.DefaultFont, textBrush, unitX, plot.Top - unitSize.Height - 4);
            }
        }

        private static void GetAxisRange(List<double> values, out double min, out double max)
        {
            min = values.Min();
            max = values.Max();
            if (Math.Abs(max - min) < 1e-9)
            {
                max += 1.0;
                min -= 1.0;
            }

            double margin = (max - min) * 0.08;
            min -= margin;
            max += margin;
        }

        private static void DrawSeries(Graphics g, Rectangle plot, List<double> values, Color color)
        {
            double min;
            double max;
            GetAxisRange(values, out min, out max);
            DrawSeries(g, plot, values, color, min, max);
        }

        private static void DrawSeries(Graphics g, Rectangle plot, List<double> values, Color color, double min, double max)
        {
            if (values.Count < 2)
            {
                return;
            }

            PointF[] points = new PointF[values.Count];
            for (int i = 0; i < values.Count; i++)
            {
                float x = plot.Left + (float)i * plot.Width / (float)(values.Count - 1);
                float normalized = (float)((values[i] - min) / (max - min));
                float y = plot.Bottom - normalized * plot.Height;
                points[i] = new PointF(x, y);
            }

            using (var pen = new Pen(color, 2.0f))
            {
                g.DrawLines(pen, points);
            }
        }
    }
}
