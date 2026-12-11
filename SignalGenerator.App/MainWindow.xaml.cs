using Microsoft.Win32;
using SignalProcessing.Core;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SignalGenerator.App
{
    public partial class MainWindow : Window
    {
        private SingleChannelSignal _currentSignal;
        private ThresholdAnalyzer _analyzer;
        private CrossingCounterSubscriber _counter;
        private SignalJournalSubscriber _journal;
        private readonly System.Collections.Generic.List<ScottPlot.Plottables.VerticalLine> _markerLines =
            new System.Collections.Generic.List<ScottPlot.Plottables.VerticalLine>();

        public MainWindow()
        {
            InitializeComponent();
            InitializeAnalysis();
        }

        private void InitializeAnalysis()
        {
            _analyzer = new ThresholdAnalyzer();
            _counter = new CrossingCounterSubscriber();
            _journal = new SignalJournalSubscriber();
            _analyzer.MarkerDetected += _counter.OnMarkerDetected;
            _analyzer.MarkerDetected += _journal.OnMarkerDetected;
        }

        private void GeneratorComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SinePanel == null) return;
            SinePanel.Visibility = GeneratorComboBox.SelectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            LinePanel.Visibility = GeneratorComboBox.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            NoisePanel.Visibility = GeneratorComboBox.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static float ReadFloat(TextBox box, string fieldName)
        {
            float value;
            if (!float.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) ||
                float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentException("Введите корректное число: " + fieldName);
            return value;
        }

        private void GenerateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var sampling = new SamplingParameters(
                    ReadFloat(SamplingRateTextBox, "частота дискретизации"),
                    ReadFloat(DurationTextBox, "длительность"));
                GeneratorParameters parameters;
                switch (GeneratorComboBox.SelectedIndex)
                {
                    case 0:
                        parameters = new SineParameters {
                            Period = ReadFloat(PeriodTextBox, "период"),
                            Phase = ReadFloat(PhaseTextBox, "фаза"),
                            Amplitude = ReadFloat(AmplitudeTextBox, "амплитуда")
                        };
                        break;
                    case 1:
                        parameters = new LineParameters {
                            K = ReadFloat(KTextBox, "k"),
                            B = ReadFloat(BTextBox, "b")
                        };
                        break;
                    case 2:
                        parameters = new NoiseParameters { Range = ReadFloat(NoiseRangeTextBox, "диапазон шума") };
                        break;
                    default:
                        throw new InvalidOperationException("Выберите тип генератора.");
                }

                ISignalGenerator generator = SignalGeneratorFactory.Create(parameters);
                _currentSignal = generator.Generate(sampling);
                ClearAnalysis();
                DrawSignal();
                StatusText.Text = "Создано отсчётов: " + _currentSignal.Data.Length;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка генерации", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void DrawSignal()
        {
            WpfPlot1.Plot.Clear();
            if (_currentSignal != null && _currentSignal.Data.Length > 0)
            {
                double[] xs = Enumerable.Range(0, _currentSignal.Data.Length)
                    .Select(i => (double)i / _currentSignal.Frequency).ToArray();
                double[] ys = _currentSignal.Data.Select(v => (double)v).ToArray();
                WpfPlot1.Plot.Add.ScatterLine(xs, ys);
            }
            WpfPlot1.Plot.Axes.AutoScale();
            WpfPlot1.Refresh();
        }

        private void AnalyzeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentSignal == null)
            {
                MessageBox.Show("Сначала сгенерируйте или загрузите сигнал.", "Анализ");
                return;
            }
            try
            {
                ClearAnalysis();
                float threshold = ReadFloat(ThresholdTextBox, "порог");
                SignalAnalysisResult result = _analyzer.Analyze(_currentSignal, threshold);
                foreach (SignalMarker marker in result.Markers)
                {
                    double time = (double)marker.SampleIndex / _currentSignal.Frequency;
                    var line = WpfPlot1.Plot.Add.VerticalLine(time);
                    line.LineColor = marker.Direction == CrossingDirection.Up
                        ? ScottPlot.Colors.Green : ScottPlot.Colors.Red;
                    _markerLines.Add(line);
                    MarkersListBox.Items.Add(string.Format(CultureInfo.InvariantCulture,
                        "{0}: t={1:F4} c, y={2:F4}", marker.Direction, time,
                        _currentSignal.Data[marker.SampleIndex]));
                }
                MarkerSummaryText.Text = string.Format("Всего: {0}; вверх: {1}; вниз: {2}",
                    result.Markers.Count, _counter.UpCount, _counter.DownCount);
                WpfPlot1.Refresh();
                StatusText.Text = "Анализ завершён.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка анализа", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ClearAnalysis()
        {
            if (_analyzer != null)
            {
                _analyzer.MarkerDetected -= _counter.OnMarkerDetected;
                _analyzer.MarkerDetected -= _journal.OnMarkerDetected;
            }
            foreach (var line in _markerLines)
                WpfPlot1.Plot.Remove(line);
            _markerLines.Clear();
            MarkersListBox.Items.Clear();
            MarkerSummaryText.Text = "Маркеры не найдены";
            if (_counter != null) _counter.Reset();
            if (_journal != null) _journal.Reset();
            if (_analyzer != null)
            {
                _analyzer.MarkerDetected += _counter.OnMarkerDetected;
                _analyzer.MarkerDetected += _journal.OnMarkerDetected;
            }
            if (WpfPlot1 != null) WpfPlot1.Refresh();
        }

        private void ClearAnalysisButton_Click(object sender, RoutedEventArgs e)
        {
            ClearAnalysis();
            StatusText.Text = "Результаты анализа очищены.";
        }

        private void SaveSignalButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentSignal == null) return;
            var dialog = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "signal.csv" };
            if (dialog.ShowDialog() == true)
                SingleChannelSignalWriter.Write(_currentSignal, dialog.FileName);
        }

        private void LoadSignalButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = "CSV (*.csv)|*.csv", CheckFileExists = true };
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    _currentSignal = SingleChannelSignalReader.Read(dialog.FileName);
                    ClearAnalysis();
                    DrawSignal();
                    StatusText.Text = "Сигнал загружен. Отсчётов: " + _currentSignal.Data.Length;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Ошибка загрузки", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
    }
}