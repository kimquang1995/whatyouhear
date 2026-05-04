using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using NAudio.Wave;

using MessageBox = System.Windows.MessageBox;
using ColorConverter = System.Windows.Media.ColorConverter;
using Color = System.Windows.Media.Color;
using Point = System.Windows.Point;

namespace WhatYouHear
{
    public partial class MainWindow : Window
    {
        private WasapiLoopbackCapture? _capture;
        private WaveFileWriter? _writer;
        private string _outputDirectory = string.Empty;
        private string _tempWavPath = string.Empty;
        
        // Manual mode
        private bool _isRecording;
        
        // Auto mode
        private bool _isAutoMode;
        private bool _isListening;
        private bool _isActuallyWriting;
        private DateTime _lastAudioTime;
        private readonly object _writeLock = new object();
        private readonly DispatcherTimer _autoDetectTimer;

        private readonly DispatcherTimer _timer;
        private TimeSpan _timeRecorded;

        public MainWindow()
        {
            InitializeComponent();
            
            _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += Timer_Tick;

            _autoDetectTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _autoDetectTimer.Tick += AutoDetectTimer_Tick;

            LoadSettings();
        }

        // --- Settings Management ---
        private string GetConfigFolder()
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DKQ_WhatYouHear");
            if (!Directory.Exists(folder)) Directory.CreateDirectory(folder);
            return folder;
        }

        private void LoadSettings()
        {
            try
            {
                string configFile = Path.Combine(GetConfigFolder(), "settings.txt");
                if (File.Exists(configFile))
                {
                    string[] lines = File.ReadAllLines(configFile);
                    if (lines.Length > 0 && Directory.Exists(lines[0]))
                    {
                        _outputDirectory = lines[0];
                    }
                    if (lines.Length > 1 && bool.TryParse(lines[1], out bool isAuto))
                    {
                        AutoModeCheckBox.IsChecked = isAuto;
                    }
                }
            }
            catch { }

            if (string.IsNullOrEmpty(_outputDirectory) || !Directory.Exists(_outputDirectory))
            {
                _outputDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            }
            PathTextBox.Text = _outputDirectory;
        }

        private void SaveSettings()
        {
            try
            {
                string configFile = Path.Combine(GetConfigFolder(), "settings.txt");
                File.WriteAllLines(configFile, new string[] { 
                    _outputDirectory, 
                    (AutoModeCheckBox.IsChecked == true).ToString() 
                });
            }
            catch { }
        }

        // --- Custom Title Bar Logic ---
        private void TitleBar_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                this.DragMove();
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void MinimizeButton_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        // --- Gradient Brushes ---
        private LinearGradientBrush GetGreenGradient()
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#1DB954"), 0));
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#128C3D"), 1));
            return brush;
        }

        private LinearGradientBrush GetRedGradient()
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FF4B4B"), 0));
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#D32F2F"), 1));
            return brush;
        }

        private void AutoModeCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            _isAutoMode = AutoModeCheckBox.IsChecked == true;
            if (_isAutoMode)
            {
                RecordButton.Content = _isListening ? "DỪNG AUTO MAI PHỤC" : "BẮT ĐẦU AUTO MAI PHỤC";
                RecordButton.Background = _isListening ? GetRedGradient() : GetGreenGradient();
            }
            else
            {
                RecordButton.Content = _isRecording ? "DỪNG THU ÂM" : "BẮT ĐẦU THU ÂM";
                RecordButton.Background = _isRecording ? GetRedGradient() : GetGreenGradient();
            }
            SaveSettings();
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new System.Windows.Forms.FolderBrowserDialog())
            {
                dialog.Description = "Chọn thư mục lưu file âm thanh";
                dialog.UseDescriptionForTitle = true;
                if (!string.IsNullOrEmpty(_outputDirectory) && Directory.Exists(_outputDirectory))
                {
                    dialog.SelectedPath = _outputDirectory;
                }

                if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    _outputDirectory = dialog.SelectedPath;
                    PathTextBox.Text = _outputDirectory;
                    SaveSettings();
                }
            }
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            _timeRecorded = _timeRecorded.Add(TimeSpan.FromSeconds(1));
            TimerText.Text = _timeRecorded.ToString(@"hh\:mm\:ss");
        }

        private void RecordButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_outputDirectory) || !Directory.Exists(_outputDirectory))
            {
                MessageBox.Show("Vui lòng chọn thư mục lưu file trước khi thu âm!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (_isAutoMode)
            {
                if (!_isListening) StartListening();
                else StopListening();
            }
            else
            {
                if (!_isRecording) StartRecording();
                else StopRecording();
            }
        }

        private void StartRecording()
        {
            try
            {
                _tempWavPath = Path.Combine(Path.GetTempPath(), $"temp_whatyouhear_{Guid.NewGuid()}.wav");
                _capture = new WasapiLoopbackCapture();
                _writer = new WaveFileWriter(_tempWavPath, _capture.WaveFormat);
                _capture.DataAvailable += OnDataAvailable;
                _capture.RecordingStopped += OnRecordingStopped;

                _capture.StartRecording();
                _isRecording = true;

                RecordButton.Content = "DỪNG THU ÂM";
                RecordButton.Background = GetRedGradient();
                StatusText.Text = "Đang thu âm...";
                StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF7676"));
                
                _timeRecorded = TimeSpan.Zero;
                TimerText.Text = "00:00:00";
                _timer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StopRecording()
        {
            try
            {
                _isRecording = false;
                _capture?.StopRecording();
                _timer.Stop();

                RecordButton.Content = "BẮT ĐẦU THU ÂM";
                RecordButton.Background = GetGreenGradient();
                StatusText.Text = "Đang xử lý xuất file định dạng chuẩn, vui lòng đợi...";
                StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E2A234"));
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StartListening()
        {
            try
            {
                _capture = new WasapiLoopbackCapture();
                _capture.DataAvailable += OnDataAvailable;
                _capture.RecordingStopped += OnRecordingStopped;
                
                _capture.StartRecording();
                _isListening = true;
                _isActuallyWriting = false;
                _autoDetectTimer.Start();

                RecordButton.Content = "DỪNG AUTO MAI PHỤC";
                RecordButton.Background = GetRedGradient();
                StatusText.Text = "Đang chờ âm thanh...";
                StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1DB954"));
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void StopListening()
        {
            try
            {
                _isListening = false;
                _autoDetectTimer.Stop();
                _capture?.StopRecording();
                
                lock (_writeLock)
                {
                    _isActuallyWriting = false;
                }

                RecordButton.Content = "BẮT ĐẦU AUTO MAI PHỤC";
                RecordButton.Background = GetGreenGradient();
                StatusText.Text = "Đã tắt Auto";
                StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888"));
                _timer.Stop();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OnDataAvailable(object? sender, WaveInEventArgs e)
        {
            if (_isAutoMode && _isListening)
            {
                float max = 0;
                for (int i = 0; i < e.BytesRecorded; i += 4)
                {
                    float sample = Math.Abs(BitConverter.ToSingle(e.Buffer, i));
                    if (sample > max) max = sample;
                }

                // Nếu có tiếng động lớn hơn 0.005 (rất nhỏ) -> bắt đầu ghi
                if (max > 0.005f)
                {
                    _lastAudioTime = DateTime.Now;
                    if (!_isActuallyWriting)
                    {
                        lock (_writeLock)
                        {
                            if (!_isActuallyWriting)
                            {
                                _tempWavPath = Path.Combine(Path.GetTempPath(), $"temp_whatyouhear_{Guid.NewGuid()}.wav");
                                _writer = new WaveFileWriter(_tempWavPath, _capture!.WaveFormat);
                                _isActuallyWriting = true;
                                
                                Dispatcher.BeginInvoke(() => {
                                    StatusText.Text = "Phát hiện có tiếng! Đang thu âm...";
                                    StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF7676"));
                                    _timeRecorded = TimeSpan.Zero;
                                    TimerText.Text = "00:00:00";
                                    _timer.Start();
                                });
                            }
                        }
                    }
                }

                if (_isActuallyWriting)
                {
                    lock (_writeLock)
                    {
                        _writer?.Write(e.Buffer, 0, e.BytesRecorded);
                    }
                }
            }
            else if (_isRecording)
            {
                _writer?.Write(e.Buffer, 0, e.BytesRecorded);
            }
        }

        private void AutoDetectTimer_Tick(object? sender, EventArgs e)
        {
            if (_isAutoMode && _isActuallyWriting)
            {
                // Nếu sau 1.5 giây mà không có âm thanh nào
                if ((DateTime.Now - _lastAudioTime).TotalSeconds > 1.5)
                {
                    string outPath;
                    string tempPath;

                    lock (_writeLock)
                    {
                        if (!_isActuallyWriting) return;
                        
                        _isActuallyWriting = false;
                        _writer?.Dispose();
                        _writer = null;

                        outPath = _outputDirectory;
                        tempPath = _tempWavPath;
                    }

                    _timer.Stop();
                    Task.Run(() => EncodeFile(tempPath, outPath));
                }
            }
        }

        private async void OnRecordingStopped(object? sender, StoppedEventArgs e)
        {
            lock (_writeLock)
            {
                _writer?.Dispose();
                _writer = null;
            }
            
            _capture?.Dispose();
            _capture = null;
            
            if (e.Exception != null)
            {
                Dispatcher.Invoke(() =>
                {
                    MessageBox.Show($"Lỗi thu âm: {e.Exception.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                    StatusText.Text = "Sẵn sàng";
                });
                return;
            }

            if (!_isAutoMode)
            {
                await Task.Run(() => EncodeFile(_tempWavPath, _outputDirectory));
            }
        }

        private void EncodeFile(string tempPath, string outDir)
        {
            Dispatcher.Invoke(() => {
                StatusText.Text = "Đang xử lý xuất file...";
                StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E2A234"));
            });

            try
            {
                // Tự động sinh tên file theo ngày giờ
                string outPath = Path.Combine(outDir, $"ThuAm_{DateTime.Now:yyyyMMdd_HHmmss}.mp3");

                using (var reader = new AudioFileReader(tempPath))
                {
                    MediaFoundationEncoder.EncodeToMp3(reader, outPath);
                }

                if (File.Exists(tempPath)) File.Delete(tempPath);

                Dispatcher.Invoke(() =>
                {
                    StatusText.Text = $"Đã lưu (Bấm để mở): {outPath}";
                    StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#888888"));
                    
                    // Nếu đang trong chế độ Auto mai phục, hiện lại chữ chờ
                    if (_isAutoMode && _isListening)
                    {
                        StatusText.Text = $"Đã lưu. Đang chờ đoạn tiếp theo...";
                        StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1DB954"));
                    }
                });
            }
            catch (Exception ex)
            {
                Dispatcher.Invoke(() =>
                {
                    string msg = $"Lỗi khi encode file: {ex.Message}";
                    if (ex.Message.Contains("AAC encoders"))
                    {
                        msg += "\n\nWindows của bạn không hỗ trợ lưu định dạng MP4/AAC với chất lượng âm thanh hiện tại. Vui lòng bấm vào nút [...] và chọn lưu với định dạng MP3!";
                    }
                    MessageBox.Show(msg, "Lỗi Lưu", MessageBoxButton.OK, MessageBoxImage.Error);
                    StatusText.Text = _isAutoMode ? "Đang chờ âm thanh..." : "Sẵn sàng";
                });
            }
        }

        protected override void OnClosed(EventArgs e)
        {
            _capture?.StopRecording();
            base.OnClosed(e);
        }
        
        private void StatusText_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (StatusText.Text.Contains("Đã lưu"))
            {
                string dir = Path.GetDirectoryName(PathTextBox.Text) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (Directory.Exists(dir))
                {
                    Process.Start("explorer.exe", dir);
                }
            }
        }
    }
}