using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using System.Windows.Media;
using Microsoft.Win32;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;

namespace AudioDecrypt
{
    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        // 解密文件列表
        private ObservableCollection<DecryptFileInfo> _decryptFiles = new ObservableCollection<DecryptFileInfo>();
        // 支持的文件扩展名
        private readonly string[] _supportedExtensions = { ".ncm", ".kgm", ".kgma", ".vpr" };
        // 解密任务是否正在运行
        private bool _isDecrypting = false;
        // 动画计时器
        private DispatcherTimer _animationTimer;
        // 上次解密时间
        private DateTime _lastDecryptTime;
        
        // 播放器相关
        private System.Windows.Controls.MediaElement _mediaElement;
        private DispatcherTimer _playbackTimer;
        private bool _isPlaying = false;
        private bool _isDraggingSlider = false;
        private int _currentTrackIndex = -1;
        private List<DecryptFileInfo> _playableFiles = new List<DecryptFileInfo>();

        public MainWindow()
        {
            InitializeComponent();
            
            // 设置数据源
            dgDecryptList.ItemsSource = _decryptFiles;
            
            // 初始化输出目录为"我的音乐"文件夹
            string myMusicPath = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
            txtOutputDir.Text = myMusicPath;
            
            // 初始化动画计时器
            _animationTimer = new DispatcherTimer();
            _animationTimer.Interval = TimeSpan.FromMilliseconds(100);
            _animationTimer.Tick += AnimationTimer_Tick;
            
            // 初始化媒体播放器
            InitializeMediaPlayer();
            
            // 初始化状态文本
            txtStatus.Text = "准备就绪";
            
            UpdateUI();
        }

        /// <summary>
        /// 初始化媒体播放器
        /// </summary>
        private void InitializeMediaPlayer()
        {
            _mediaElement = new System.Windows.Controls.MediaElement();
            _mediaElement.LoadedBehavior = System.Windows.Controls.MediaState.Manual;
            _mediaElement.UnloadedBehavior = System.Windows.Controls.MediaState.Manual;
            _mediaElement.Volume = 0.5; // 50% 音量
            
            // 添加事件监听
            _mediaElement.MediaOpened += MediaElement_MediaOpened;
            _mediaElement.MediaEnded += MediaElement_MediaEnded;
            _mediaElement.MediaFailed += MediaElement_MediaFailed;
            
            // 初始化播放进度计时器
            _playbackTimer = new DispatcherTimer();
            _playbackTimer.Interval = TimeSpan.FromMilliseconds(500);
            _playbackTimer.Tick += PlaybackTimer_Tick;
            
            // 将 MediaElement 添加到可视化树中（虽然不可见，但需要这样做）
            this.ContentGrid.Children.Add(_mediaElement);
        }

        /// <summary>
        /// 动画计时器Tick事件
        /// </summary>
        private void AnimationTimer_Tick(object sender, EventArgs e)
        {
            // 在此添加动画更新逻辑
            int dots = (int)((DateTime.Now - _lastDecryptTime).TotalSeconds % 4);
            string statusText = "解密中";
            for (int i = 0; i < dots; i++) statusText += ".";
            
            txtStatus.Text = statusText;
        }

        /// <summary>
        /// 选择文件按钮点击事件
        /// </summary>
        private void btnSelectFile_Click(object sender, RoutedEventArgs e)
        {
            if (_isDecrypting)
            {
                ShowMessage("正在解密中，请等待完成后再操作", "提示", MessageBoxImage.Information);
                return;
            }

            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Filter = "支持的音乐文件|*.ncm;*.kgm;*.kgma;*.vpr|所有文件|*.*",
                Multiselect = true,
                Title = "选择要解密的音乐文件"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                bool filesAdded = false;
                
                foreach (string filePath in openFileDialog.FileNames)
                {
                    if (AddFileToList(filePath))
                        filesAdded = true;
                }
                
                // 显示第一个选择的文件路径
                if (openFileDialog.FileNames.Length > 0)
                {
                    txtFilePath.Text = openFileDialog.FileNames[0];
                    if (openFileDialog.FileNames.Length > 1)
                    {
                        txtFilePath.Text += $" (共选择了 {openFileDialog.FileNames.Length} 个文件)";
                    }
                }
                
                UpdateUI();
                
                // 添加文件成功的提示
                if (filesAdded)
                {
                    txtStatus.Text = $"已添加 {openFileDialog.FileNames.Length} 个文件，准备就绪";
                }
            }
        }

        /// <summary>
        /// 选择文件夹按钮点击事件
        /// </summary>
        private void btnSelectFolder_Click(object sender, RoutedEventArgs e)
        {
            if (_isDecrypting)
            {
                ShowMessage("正在解密中，请等待完成后再操作", "提示", MessageBoxImage.Information);
                return;
            }

            FolderBrowserDialog folderBrowser = new FolderBrowserDialog
            {
                Description = "选择包含加密音乐文件的文件夹",
                ShowNewFolderButton = false
            };

            if (folderBrowser.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                string folderPath = folderBrowser.SelectedPath;
                txtFilePath.Text = folderPath;  // 更新文本框显示选择的文件夹路径
                
                string[] files = Directory.GetFiles(folderPath, "*.*", SearchOption.AllDirectories)
                    .Where(f => _supportedExtensions.Contains(Path.GetExtension(f).ToLower()))
                    .ToArray();

                int validFilesAdded = 0;
                foreach (string filePath in files)
                {
                    if (AddFileToList(filePath))
                        validFilesAdded++;
                }
                
                if (files.Length > 0)
                {
                    txtFilePath.Text += $" (找到 {files.Length} 个文件)";
                    if (validFilesAdded > 0)
                    {
                        txtStatus.Text = $"已添加 {validFilesAdded} 个文件，准备就绪";
                    }
                }
                else
                {
                    txtFilePath.Text += " (未找到支持的音乐文件)";
                    txtStatus.Text = "未找到支持的音乐文件";
                }
                
                UpdateUI();
            }
        }

        /// <summary>
        /// 选择输出目录按钮点击事件
        /// </summary>
        private void btnSelectOutputDir_Click(object sender, RoutedEventArgs e)
        {
            if (_isDecrypting)
            {
                ShowMessage("正在解密中，请等待完成后再操作", "提示", MessageBoxImage.Information);
                return;
            }

            FolderBrowserDialog folderBrowser = new FolderBrowserDialog
            {
                Description = "选择解密音乐文件的输出文件夹",
                ShowNewFolderButton = true
            };

            if (!string.IsNullOrEmpty(txtOutputDir.Text))
            {
                folderBrowser.SelectedPath = txtOutputDir.Text;
            }

            if (folderBrowser.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                txtOutputDir.Text = folderBrowser.SelectedPath;
                
                // 如果选择了文件但开始解密按钮还未启用，启用它
                if (_decryptFiles.Count > 0)
                {
                    btnStartDecrypt.IsEnabled = true;
                }
                
                txtStatus.Text = $"输出目录已设置: {Path.GetFileName(folderBrowser.SelectedPath)}";
            }
        }

        /// <summary>
        /// 开始解密按钮点击事件
        /// </summary>
        private async void btnStartDecrypt_Click(object sender, RoutedEventArgs e)
        {
            if (_isDecrypting || _decryptFiles.Count == 0)
            {
                return;
            }

            try
            {
                _isDecrypting = true;
                _lastDecryptTime = DateTime.Now;
                UpdateUI();

                // 获取输出目录
                string outputDir = txtOutputDir.Text;
                if (string.IsNullOrEmpty(outputDir))
                {
                    outputDir = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
                    txtOutputDir.Text = outputDir;
                }

                // 确保输出目录存在
                if (!Directory.Exists(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                }

                txtStatus.Text = "正在解密...";
                
                // 启动动画计时器
                _animationTimer.Start();

                // 开始解密任务
                await Task.Run(() => DecryptFiles(outputDir));
                
                // 停止动画计时器
                _animationTimer.Stop();

                txtStatus.Text = $"解密完成，共处理 {_decryptFiles.Count} 个文件，输出到 {Path.GetFileName(outputDir)}";
                
                // 显示完成消息
                ShowMessage($"成功解密 {_decryptFiles.Count} 个文件！\n输出目录: {outputDir}", "操作成功", MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                _animationTimer.Stop();
                ShowMessage($"解密过程中发生错误: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                txtStatus.Text = "解密出错";
            }
            finally
            {
                _isDecrypting = false;
                UpdateUI();
            }
        }

        /// <summary>
        /// 清空列表按钮点击事件
        /// </summary>
        private void btnClearList_Click(object sender, RoutedEventArgs e)
        {
            if (_isDecrypting)
            {
                ShowMessage("正在解密中，请等待完成后再操作", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (_decryptFiles.Count > 0)
            {
                _decryptFiles.Clear();
                txtFilePath.Text = string.Empty;
                txtStatus.Text = "列表已清空，请添加文件";
                UpdateUI();
            }
        }

        /// <summary>
        /// 解密文件
        /// </summary>
        private void DecryptFiles(string outputDir)
        {
            int successCount = 0;
            int errorCount = 0;
            
            for (int i = 0; i < _decryptFiles.Count; i++)
            {
                DecryptFileInfo fileInfo = _decryptFiles[i];
                
                // 更新状态，所有文件重新标记为处理中
                UpdateFileStatus(i, "处理中...");
                
                // 更新当前正在处理的文件信息
                UpdateCurrentFileInfo(i + 1, _decryptFiles.Count, fileInfo.FileName);

                try
                {
                    // 创建解密配置
                    MusicDecryptConfig config = new MusicDecryptConfig
                    {
                        FilePath = fileInfo.FilePath,
                        OutputDir = outputDir,
                        EnableCloudKey = false
                    };

                    // 创建解密器
                    MusicDecryptorBase decryptor = MusicDecryptorFactory.Create(fileInfo.FilePath);
                    
                    // 执行解密
                    decryptor.Decrypt(config);
                    
                    // 更新状态为成功
                    UpdateFileStatus(i, "成功");
                    
                    // 优化输出文件查找逻辑
                    string outputFile = FindOutputFile(decryptor, outputDir, fileInfo.FilePath);
                    
                    if (!string.IsNullOrEmpty(outputFile))
                    {
                        // 更新输出文件路径
                        UpdateOutputFile(i, outputFile);
                    }
                    else
                    {
                        // 找不到输出文件，使用默认文本
                        UpdateOutputFile(i, "解密成功，但无法确定输出文件");
                    }
                    
                    successCount++;
                }
                catch (Exception ex)
                {
                    // 更新状态为错误
                    UpdateFileStatus(i, "错误");
                    
                    // 输出错误消息到控制台
                    Console.WriteLine($"解密文件 {fileInfo.FileName} 失败: {ex.Message}");
                    errorCount++;
                }
            }
            
            // 更新最终状态显示
            Dispatcher.Invoke(() => {
                txtStatus.Text = $"解密完成: {successCount} 成功, {errorCount} 失败";
                
                // 重置窗口标题
                Title = "音乐文件解密工具";
            });
        }
        
        /// <summary>
        /// 查找解密后的输出文件
        /// </summary>
        private string FindOutputFile(MusicDecryptorBase decryptor, string outputDir, string inputFilePath)
        {
            // 先尝试直接从NcmDecryptor中获取输出路径（如果是NcmDecryptor类型）
            if (decryptor is NcmDecryptor ncmDecryptor && !string.IsNullOrEmpty(ncmDecryptor.OutputFilePath))
            {
                return ncmDecryptor.OutputFilePath;
            }
            
            // 如果不是NcmDecryptor或无法获取，则进行推断
            // 1. 查找最近修改的文件
            DirectoryInfo dirInfo = new DirectoryInfo(outputDir);
            if (dirInfo.Exists)
            {
                // 获取所有mp3和flac文件
                FileInfo[] files = dirInfo.GetFiles("*.mp3").Concat(dirInfo.GetFiles("*.flac")).ToArray();
                
                // 按修改时间排序，获取最近修改的文件
                FileInfo latestFile = files.OrderByDescending(f => f.LastWriteTime).FirstOrDefault();
                
                if (latestFile != null && (DateTime.Now - latestFile.LastWriteTime).TotalSeconds < 10)
                {
                    // 如果最近修改的文件是在10秒内创建的，认为这是输出文件
                    return latestFile.FullName;
                }
            }
            
            // 2. 使用基于输入文件名的推测
            string baseFileName = Path.GetFileNameWithoutExtension(inputFilePath);
            string[] possibleExtensions = { ".mp3", ".flac" };
            
            foreach (string ext in possibleExtensions)
            {
                // 尝试直接匹配文件名
                string potentialFile = Path.Combine(outputDir, baseFileName + ext);
                if (File.Exists(potentialFile))
                {
                    return potentialFile;
                }
                
                // 尝试查找包含原文件名的文件
                FileInfo[] matchingFiles = dirInfo.GetFiles($"*{baseFileName}*{ext}");
                if (matchingFiles.Length > 0)
                {
                    return matchingFiles[0].FullName;
                }
            }
            
            return string.Empty;
        }
        
        /// <summary>
        /// 更新输出文件路径
        /// </summary>
        private void UpdateOutputFile(int index, string outputFile)
        {
            Dispatcher.Invoke(() =>
            {
                if (index >= 0 && index < _decryptFiles.Count)
                {
                    // 如果是完整路径，只显示文件名
                    if (File.Exists(outputFile))
                    {
                        _decryptFiles[index].OutputFile = Path.GetFileName(outputFile);
                        _decryptFiles[index].FullOutputPath = outputFile;
                    }
                    else
                    {
                        _decryptFiles[index].OutputFile = outputFile; // 可能是一个状态消息
                    }
                    dgDecryptList.Items.Refresh();
                }
            });
        }

        /// <summary>
        /// 添加文件到列表
        /// </summary>
        private bool AddFileToList(string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;
                
            string ext = Path.GetExtension(filePath).ToLower();
            if (!_supportedExtensions.Contains(ext))
                return false;
                
            // 检查文件是否已在列表中
            if (_decryptFiles.Any(f => f.FilePath == filePath))
                return false;
                
            // 获取文件类型
            string fileType = ext.TrimStart('.').ToUpper();
            
            // 创建解密文件信息对象
            DecryptFileInfo fileInfo = new DecryptFileInfo
            {
                FilePath = filePath,
                FileName = Path.GetFileName(filePath),
                Status = "等待中",
                FileType = fileType,
                OutputFile = "待解密",
                FullOutputPath = "",
                CanPlay = false
            };
            
            // 添加到列表
            _decryptFiles.Add(fileInfo);
            
            return true;
        }

        /// <summary>
        /// 更新当前处理的文件信息
        /// </summary>
        private void UpdateCurrentFileInfo(int current, int total, string fileName)
        {
            Dispatcher.Invoke(() =>
            {
                // 在标题后显示当前处理文件的进度
                Title = $"音乐文件解密工具 - 正在处理: [{current}/{total}] {fileName}";
            });
        }

        /// <summary>
        /// 更新文件状态
        /// </summary>
        private void UpdateFileStatus(int index, string status)
        {
            Dispatcher.Invoke(() =>
            {
                if (index >= 0 && index < _decryptFiles.Count)
                {
                    _decryptFiles[index].Status = status;
                    dgDecryptList.Items.Refresh();
                }
            });
        }

        /// <summary>
        /// 更新UI状态
        /// </summary>
        private void UpdateUI()
        {
            btnSelectFile.IsEnabled = !_isDecrypting;
            btnSelectFolder.IsEnabled = !_isDecrypting;
            btnSelectOutputDir.IsEnabled = !_isDecrypting;
            btnClearList.IsEnabled = !_isDecrypting && _decryptFiles.Count > 0;
            
            // 只有在未解密且有文件时才能启用解密按钮
            btnStartDecrypt.IsEnabled = !_isDecrypting && _decryptFiles.Count > 0;
            
            // 重置标题
            if (!_isDecrypting && !Title.Contains("-"))
            {
                Title = "音乐文件解密工具";
            }
        }
        
        /// <summary>
        /// 显示消息
        /// </summary>
        private void ShowMessage(string message, string title, MessageBoxImage icon)
        {
            System.Windows.MessageBox.Show(this, message, title, MessageBoxButton.OK, icon);
        }
        
        /// <summary>
        /// 显示消息
        /// </summary>
        private void ShowMessage(string message, string title, MessageBoxButton button, MessageBoxImage icon)
        {
            System.Windows.MessageBox.Show(this, message, title, button, icon);
        }
        
        /// <summary>
        /// 拖放入口事件
        /// </summary>
        private void Window_DragEnter(object sender, System.Windows.DragEventArgs e)
        {
            // 检查是否正在解密
            if (_isDecrypting)
            {
                e.Effects = System.Windows.DragDropEffects.None;
                e.Handled = true;
                return;
            }
            
            // 检查是否包含文件
            if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
            {
                // 获取拖拽的文件
                string[] files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
                
                // 检查文件是否有效
                bool hasValidFiles = false;
                foreach (string file in files)
                {
                    if (File.Exists(file) && _supportedExtensions.Contains(Path.GetExtension(file).ToLower()))
                    {
                        hasValidFiles = true;
                        break;
                    }
                    else if (Directory.Exists(file))
                    {
                        // 如果是文件夹，检查是否包含有效文件
                        string[] dirFiles = Directory.GetFiles(file, "*.*", SearchOption.AllDirectories)
                            .Where(f => _supportedExtensions.Contains(Path.GetExtension(f).ToLower()))
                            .ToArray();
                        
                        if (dirFiles.Length > 0)
                        {
                            hasValidFiles = true;
                            break;
                        }
                    }
                }
                
                if (hasValidFiles)
                {
                    e.Effects = System.Windows.DragDropEffects.Copy;
                    // 显示拖放遮罩
                    dropOverlay.Visibility = Visibility.Visible;
                }
                else
                {
                    e.Effects = System.Windows.DragDropEffects.None;
                }
            }
            else
            {
                e.Effects = System.Windows.DragDropEffects.None;
            }
            
            e.Handled = true;
        }
        
        /// <summary>
        /// 拖放完成事件
        /// </summary>
        private void Window_Drop(object sender, System.Windows.DragEventArgs e)
        {
            // 隐藏拖放遮罩
            dropOverlay.Visibility = Visibility.Collapsed;
            
            // 检查是否正在解密
            if (_isDecrypting)
            {
                ShowMessage("正在解密中，请等待完成后再操作", "提示", MessageBoxImage.Information);
                return;
            }
            
            // 检查是否包含文件
            if (e.Data.GetDataPresent(System.Windows.DataFormats.FileDrop))
            {
                // 获取拖拽的文件
                string[] files = (string[])e.Data.GetData(System.Windows.DataFormats.FileDrop);
                
                int validFilesAdded = 0;
                int totalFilesFound = 0;
                
                foreach (string path in files)
                {
                    if (File.Exists(path))
                    {
                        // 添加单个文件
                        if (AddFileToList(path))
                        {
                            validFilesAdded++;
                            totalFilesFound++;
                        }
                    }
                    else if (Directory.Exists(path))
                    {
                        // 如果是文件夹，添加所有支持的文件
                        string[] dirFiles = Directory.GetFiles(path, "*.*", SearchOption.AllDirectories)
                            .Where(f => _supportedExtensions.Contains(Path.GetExtension(f).ToLower()))
                            .ToArray();
                        
                        totalFilesFound += dirFiles.Length;
                        
                        foreach (string file in dirFiles)
                        {
                            if (AddFileToList(file))
                            {
                                validFilesAdded++;
                            }
                        }
                    }
                }
                
                // 更新UI
                UpdateUI();
                
                // 添加文件成功的提示
                if (validFilesAdded > 0)
                {
                    // 显示第一个文件路径
                    if (files.Length == 1)
                    {
                        if (File.Exists(files[0]))
                        {
                            txtFilePath.Text = files[0];
                        }
                        else
                        {
                            txtFilePath.Text = files[0] + $" (找到 {totalFilesFound} 个文件)";
                        }
                    }
                    else
                    {
                        txtFilePath.Text = $"拖放了 {files.Length} 个项目 (找到 {totalFilesFound} 个文件)";
                    }
                    
                    txtStatus.Text = $"已添加 {validFilesAdded} 个文件，准备就绪";
                    
                    // 播放添加成功的动画
                    AnimateDropSuccess();
                }
                else if (totalFilesFound == 0)
                {
                    txtStatus.Text = "未找到支持的音乐文件";
                }
            }
        }
        
        /// <summary>
        /// 拖放成功动画
        /// </summary>
        private void AnimateDropSuccess()
        {
            // 创建闪烁效果
            ColorAnimation colorAnimation = new ColorAnimation();
            
            // 修复类型转换
            Color primaryColor = Colors.Blue;
            Color backgroundColor = Colors.White;
            try 
            {
                primaryColor = (Color)FindResource("PrimaryColor");
                backgroundColor = (Color)FindResource("BackgroundColor");
            }
            catch
            {
                // 如果无法获取资源，使用预定义的蓝色和白色
                primaryColor = Color.FromRgb(61, 132, 245);
                backgroundColor = Color.FromRgb(240, 247, 255);
            }
            
            colorAnimation.From = primaryColor;
            colorAnimation.To = backgroundColor;
            colorAnimation.Duration = TimeSpan.FromSeconds(0.3);
            colorAnimation.AutoReverse = true;
            
            // 应用到DataGrid边框
            SolidColorBrush borderBrush = new SolidColorBrush(primaryColor);
            dgDecryptList.BorderBrush = borderBrush;
            borderBrush.BeginAnimation(SolidColorBrush.ColorProperty, colorAnimation);
            
            // 1秒后重置边框颜色
            DispatcherTimer timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += (s, args) =>
            {
                // 使用预定义的边框颜色
                dgDecryptList.BorderBrush = new SolidColorBrush(Color.FromRgb(220, 230, 240)); // BorderColor
                timer.Stop();
            };
            timer.Start();
        }

        /// <summary>
        /// 关于按钮点击事件
        /// </summary>
        private void btnAbout_Click(object sender, RoutedEventArgs e)
        {
            // 显示关于窗口
            aboutOverlay.Visibility = Visibility.Visible;
            
            // 添加动画效果
            ScaleTransform scale = new ScaleTransform(0.8, 0.8);
            aboutOverlay.RenderTransform = scale;
            
            DoubleAnimation scaleXAnimation = new DoubleAnimation();
            scaleXAnimation.From = 0.8;
            scaleXAnimation.To = 1.0;
            scaleXAnimation.Duration = TimeSpan.FromSeconds(0.2);
            
            DoubleAnimation scaleYAnimation = new DoubleAnimation();
            scaleYAnimation.From = 0.8;
            scaleYAnimation.To = 1.0;
            scaleYAnimation.Duration = TimeSpan.FromSeconds(0.2);
            
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleXAnimation);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleYAnimation);
        }
        
        /// <summary>
        /// 关闭关于窗口按钮点击事件
        /// </summary>
        private void btnCloseAbout_Click(object sender, RoutedEventArgs e)
        {
            // 隐藏关于窗口
            aboutOverlay.Visibility = Visibility.Collapsed;
        }

        #region 播放器事件处理

        /// <summary>
        /// 播放/暂停按钮点击
        /// </summary>
        private void btnPlayPause_Click(object sender, RoutedEventArgs e)
        {
            if (_isPlaying)
            {
                Pause();
            }
            else
            {
                if (_currentTrackIndex >= 0 && _currentTrackIndex < _playableFiles.Count)
                {
                    Play(_playableFiles[_currentTrackIndex]);
                }
                else if (_playableFiles.Count > 0)
                {
                    // 如果没有当前播放歌曲，但有可播放的歌曲，播放第一首
                    Play(_playableFiles[0]);
                }
            }
        }

        /// <summary>
        /// 上一首按钮点击
        /// </summary>
        private void btnPrevious_Click(object sender, RoutedEventArgs e)
        {
            if (_playableFiles.Count == 0) return;
            
            int newIndex = _currentTrackIndex - 1;
            if (newIndex < 0)
            {
                newIndex = _playableFiles.Count - 1;
            }
            Play(_playableFiles[newIndex]);
        }

        /// <summary>
        /// 下一首按钮点击
        /// </summary>
        private void btnNext_Click(object sender, RoutedEventArgs e)
        {
            if (_playableFiles.Count == 0) return;
            
            int newIndex = _currentTrackIndex + 1;
            if (newIndex >= _playableFiles.Count)
            {
                newIndex = 0;
            }
            Play(_playableFiles[newIndex]);
        }

        /// <summary>
        /// 播放列表中的项目
        /// </summary>
        private void btnPlayItem_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn != null && btn.DataContext is DecryptFileInfo fileInfo)
            {
                Play(fileInfo);
            }
        }

        /// <summary>
        /// 音量滑块值改变
        /// </summary>
        private void sliderVolume_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_mediaElement != null)
            {
                _mediaElement.Volume = sliderVolume.Value / 100.0;
            }
        }

        /// <summary>
        /// 进度条开始拖动
        /// </summary>
        private void sliderProgress_DragStarted(object sender, System.Windows.Controls.Primitives.DragStartedEventArgs e)
        {
            _isDraggingSlider = true;
        }

        /// <summary>
        /// 进度条拖动结束
        /// </summary>
        private void sliderProgress_DragCompleted(object sender, System.Windows.Controls.Primitives.DragCompletedEventArgs e)
        {
            if (_mediaElement != null && _mediaElement.NaturalDuration.HasTimeSpan)
            {
                TimeSpan newPosition = TimeSpan.FromSeconds(sliderProgress.Value * _mediaElement.NaturalDuration.TimeSpan.TotalSeconds / 100);
                _mediaElement.Position = newPosition;
            }
            _isDraggingSlider = false;
        }

        /// <summary>
        /// 媒体打开事件
        /// </summary>
        private void MediaElement_MediaOpened(object sender, RoutedEventArgs e)
        {
            if (_mediaElement.NaturalDuration.HasTimeSpan)
            {
                txtTotalTime.Text = FormatTime(_mediaElement.NaturalDuration.TimeSpan);
            }
        }

        /// <summary>
        /// 媒体播放结束事件
        /// </summary>
        private void MediaElement_MediaEnded(object sender, RoutedEventArgs e)
        {
            // 自动播放下一首
            btnNext_Click(sender, e);
        }

        /// <summary>
        /// 媒体加载失败事件
        /// </summary>
        private void MediaElement_MediaFailed(object sender, ExceptionRoutedEventArgs e)
        {
            ShowMessage($"无法播放此文件: {e.ErrorException.Message}", "播放错误", MessageBoxButton.OK, MessageBoxImage.Error);
            Stop();
        }

        /// <summary>
        /// 播放进度计时器事件
        /// </summary>
        private void PlaybackTimer_Tick(object sender, EventArgs e)
        {
            if (_mediaElement != null && _mediaElement.NaturalDuration.HasTimeSpan && !_isDraggingSlider)
            {
                TimeSpan current = _mediaElement.Position;
                TimeSpan total = _mediaElement.NaturalDuration.TimeSpan;
                
                txtCurrentTime.Text = FormatTime(current);
                
                if (total.TotalSeconds > 0)
                {
                    double progress = (current.TotalSeconds / total.TotalSeconds) * 100;
                    sliderProgress.Value = progress;
                }
            }
        }

        #endregion

        #region 播放器方法

        /// <summary>
        /// 播放指定文件
        /// </summary>
        private void Play(DecryptFileInfo fileInfo)
        {
            if (!fileInfo.CanPlay || string.IsNullOrEmpty(fileInfo.FullOutputPath))
            {
                ShowMessage("此文件尚未解密或无法播放", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            
            if (!File.Exists(fileInfo.FullOutputPath))
            {
                ShowMessage("输出文件不存在，可能已被删除", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            
            // 更新播放列表
            UpdatePlayableFiles();
            
            // 查找当前文件在播放列表中的索引
            _currentTrackIndex = _playableFiles.FindIndex(f => f.FullOutputPath == fileInfo.FullOutputPath);
            
            // 开始播放
            try
            {
                _mediaElement.Source = new Uri(fileInfo.FullOutputPath, UriKind.Absolute);
                _mediaElement.Play();
                _isPlaying = true;
                btnPlayPause.Content = "⏸";
                
                // 更新当前歌曲显示
                txtCurrentSong.Text = fileInfo.OutputFile;
                
                // 启动进度计时器
                _playbackTimer.Start();
            }
            catch (Exception ex)
            {
                ShowMessage($"播放失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 暂停播放
        /// </summary>
        private void Pause()
        {
            if (_mediaElement != null && _isPlaying)
            {
                _mediaElement.Pause();
                _isPlaying = false;
                btnPlayPause.Content = "▶";
            }
        }

        /// <summary>
        /// 停止播放
        /// </summary>
        private void Stop()
        {
            if (_mediaElement != null)
            {
                _mediaElement.Stop();
                _playbackTimer.Stop();
                _isPlaying = false;
                btnPlayPause.Content = "▶";
                txtCurrentSong.Text = "当前未播放任何歌曲";
                sliderProgress.Value = 0;
                txtCurrentTime.Text = "0:00";
                txtTotalTime.Text = "0:00";
            }
        }

        /// <summary>
        /// 更新可播放文件列表
        /// </summary>
        private void UpdatePlayableFiles()
        {
            _playableFiles = _decryptFiles.Where(f => f.CanPlay).ToList();
        }

        /// <summary>
        /// 格式化时间显示
        /// </summary>
        private string FormatTime(TimeSpan time)
        {
            return $"{(int)time.TotalMinutes}:{time.Seconds:D2}";
        }

        #endregion
    }

    /// <summary>
    /// 解密文件信息
    /// </summary>
    public class DecryptFileInfo : System.ComponentModel.INotifyPropertyChanged
    {
        private string _filePath = "";
        private string _fileName = "";
        private string _status = "";
        private string _fileType = "";
        private string _outputFile = "";
        private string _fullOutputPath = "";
        private bool _canPlay = false;

        public string FilePath
        {
            get { return _filePath; }
            set { _filePath = value; OnPropertyChanged(nameof(FilePath)); }
        }

        public string FileName
        {
            get { return _fileName; }
            set { _fileName = value; OnPropertyChanged(nameof(FileName)); }
        }

        public string Status
        {
            get { return _status; }
            set
            {
                _status = value;
                OnPropertyChanged(nameof(Status));
                // 当状态为成功时，启用播放
                CanPlay = value == "成功";
            }
        }

        public string FileType
        {
            get { return _fileType; }
            set { _fileType = value; OnPropertyChanged(nameof(FileType)); }
        }

        public string OutputFile
        {
            get { return _outputFile; }
            set { _outputFile = value; OnPropertyChanged(nameof(OutputFile)); }
        }

        public string FullOutputPath
        {
            get { return _fullOutputPath; }
            set { _fullOutputPath = value; OnPropertyChanged(nameof(FullOutputPath)); }
        }

        public bool CanPlay
        {
            get { return _canPlay; }
            set { _canPlay = value; OnPropertyChanged(nameof(CanPlay)); }
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(propertyName));
        }
    }
} 