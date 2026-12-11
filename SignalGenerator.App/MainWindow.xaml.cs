using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using SignalProcessing.Core;

namespace SignalGenerator.App
{
    public enum SignalType
    {
        Sine,
        Line,
        Noise
    }

    public partial class MainWindow : Window
    {
        private readonly List<SingleChannelSignal> _signals = new List<SingleChannelSignal>();
        private readonly ThresholdAnalyzer _analyzer = new ThresholdAnalyzer();
        private readonly CrossingCounterSubscriber _counter = new CrossingCounterSubscriber();
        private readonly SignalJournalSubscriber _journal = new SignalJournalSubscriber();
        private SignalMarkerRenderer _markerRenderer;
        private SignalAnalysisResult _analysisResult;

        public MainWindow()
        {
            InitializeComponent();

            SignalTypeComboBox.ItemsSource = Enum.GetValues(typeof(SignalType));
            SignalTypeComboBox.SelectedIndex = 0;

            _markerRenderer = new SignalMarkerRenderer(SignalPlot.Plot);
            _analyzer.MarkerDetected += ShowMarker;
            _analyzer.MarkerDetected += AppendMarkerRow;
            _analyzer.MarkerDetected += _counter.OnMarkerDetected;
            _analyzer.MarkerDetected += _journal.OnMarkerDetected;
        }

        private void ShowMarker(object sender, MarkerDetectedEventArgs e)
        {
            _markerRenderer?.AddMarker(e.Time, e.Value, e.Marker.Direction);
        }

        private void AppendMarkerRow(object sender, MarkerDetectedEventArgs e)
        {
            string directionText = e.Marker.Direction == CrossingDirection.Up ? "вверх" : "вниз";
            MarkerListBox.Items.Add($"{e.Time:F3} с; {e.Value}; {directionText}");
        }

        private void ClearAnalysis()
        {
            _markerRenderer?.ClearMarkers();
            MarkerListBox.Items.Clear();
            SummaryTextBlock.Text = "Найдено пересечений: 0";
            CounterSummaryTextBlock.Text = "Вверх: 0, Вниз: 0";
            _counter.Reset();
            _journal.Reset();
            _analysisResult = null;
        }

        private void AddSignal(SingleChannelSignal signal)
        {
            ClearAnalysis();
            _signals.Add(signal);

            double[] xs = new double[signal.Data.Length];
            double[] ys = new double[signal.Data.Length];
            for (int i = 0; i < signal.Data.Length; i++)
            {
                xs[i] = i / (double)signal.Frequency;
                ys[i] = signal.Data[i];
            }

            SignalPlot.Plot.Add.ScatterLine(xs, ys);
            SignalPlot.Plot.Axes.AutoScale();
            SignalPlot.Refresh();
        }

        private void SignalTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SinePanel == null || LinePanel == null || NoisePanel == null)
                return;

            var selected = (SignalType)SignalTypeComboBox.SelectedItem;
            SinePanel.Visibility = selected == SignalType.Sine ? Visibility.Visible : Visibility.Collapsed;
            LinePanel.Visibility = selected == SignalType.Line ? Visibility.Visible : Visibility.Collapsed;
            NoisePanel.Visibility = selected == SignalType.Noise ? Visibility.Visible : Visibility.Collapsed;
        }

        private static bool TryParseFloat(TextBox box, string fieldName, out float value)
        {
            if (!float.TryParse(box.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || float.IsNaN(value) || float.IsInfinity(value))
            {
                MessageBox.Show($"Некорректное значение поля «{fieldName}».", "Ошибка ввода");
                return false;
            }
            return true;
        }

        private GeneratorParameters ReadParameters(SignalType type)
        {
            switch (type)
            {
                case SignalType.Sine:
                    if (!TryParseFloat(PeriodTextBox, "Период", out float period)
                        || !TryParseFloat(PhaseTextBox, "Фаза", out float phase)
                        || !TryParseFloat(AmplitudeTextBox, "Амплитуда", out float amp))
                        return null;
                    return new SineParameters { Period = period, Phase = phase, Amplitude = amp };

                case SignalType.Line:
                    if (!TryParseFloat(KTextBox, "k", out float k)
                        || !TryParseFloat(BTextBox, "b", out float b))
                        return null;
                    return new LineParameters { K = k, B = b };

                case SignalType.Noise:
                    if (!TryParseFloat(RangeTextBox, "Размах", out float range))
                        return null;
                    return new NoiseParameters { Range = range };

                default:
                    return null;
            }
        }

        private void GenerateButton_Click(object sender, RoutedEventArgs e)
        {
            if (!TryParseFloat(SamplingRateTextBox, "Частота", out float rate)
                || !TryParseFloat(DurationTextBox, "Длина", out float duration))
                return;

            var selected = (SignalType)SignalTypeComboBox.SelectedItem;
            GeneratorParameters parameters = ReadParameters(selected);
            if (parameters == null)
                return;

            try
            {
                var sampling = new SamplingParameters(rate, duration);
                ISignalGenerator generator = SignalGeneratorFactory.Create(parameters);
                SingleChannelSignal signal = generator.Generate(sampling);
                AddSignal(signal);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка генерации");
            }
        }

        private void SumButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AddSignal(SignalOperations.Sum(_signals));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка сложения");
            }
        }

        private void ConcatButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AddSignal(SignalOperations.Concat(_signals));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка склейки");
            }
        }

        private void ResampleButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0)
            {
                MessageBox.Show("Нет сигнала для изменения частоты.", "Информация");
                return;
            }
            if (!TryParseFloat(NewFreqTextBox, "Новая частота", out float newFreq))
                return;

            try
            {
                SingleChannelSignal resampled = Resampler.Resample(_signals[_signals.Count - 1], newFreq);
                ClearAnalysis();
                _signals.RemoveAt(_signals.Count - 1);
                var list = SignalPlot.Plot.PlottableList;
                if (list.Count > 0)
                    SignalPlot.Plot.Remove(list[list.Count - 1]);

                _signals.Add(resampled);
                double[] xs = new double[resampled.Data.Length];
                double[] ys = new double[resampled.Data.Length];
                for (int i = 0; i < resampled.Data.Length; i++)
                {
                    xs[i] = i / (double)resampled.Frequency;
                    ys[i] = resampled.Data[i];
                }
                SignalPlot.Plot.Add.ScatterLine(xs, ys);
                SignalPlot.Plot.Axes.AutoScale();
                SignalPlot.Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка ресамплинга");
            }
        }

        private void FilterOfflineButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0) return;
            if (!TryParseFloat(WindowSecTextBox, "Окно", out float windowSec)) return;

            try
            {
                var last = _signals[_signals.Count - 1];
                int windowSize = (int)(windowSec * last.Frequency + 0.5);
                if (windowSize % 2 == 0) windowSize++;
                float[] filtered = OfflineFilter.Filter(last.Data, windowSize);
                AddSignal(new SingleChannelSignal(filtered, last.Frequency));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка фильтрации");
            }
        }

        private void FilterOnlineButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0) return;
            if (!TryParseFloat(WindowSecTextBox, "Окно", out float windowSec)) return;

            try
            {
                var last = _signals[_signals.Count - 1];
                int windowSize = Math.Max(1, (int)(windowSec * last.Frequency + 0.5));
                var filter = new OnlineFilter(windowSize);
                float[] filtered = filter.Filter(last.Data);
                AddSignal(new SingleChannelSignal(filtered, last.Frequency));
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка фильтрации");
            }
        }

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0) return;
            ClearAnalysis();
            _signals.RemoveAt(_signals.Count - 1);
            var list = SignalPlot.Plot.PlottableList;
            if (list.Count > 0)
                SignalPlot.Plot.Remove(list[list.Count - 1]);
            SignalPlot.Plot.Axes.AutoScale();
            SignalPlot.Refresh();
        }

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            ClearAnalysis();
            _signals.Clear();
            SignalPlot.Plot.Clear();
            _markerRenderer = new SignalMarkerRenderer(SignalPlot.Plot);
            SignalPlot.Refresh();
        }

        private void LoadButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog { Filter = "CSV-файл (*.csv)|*.csv", CheckFileExists = true };
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    AddSignal(SingleChannelSignalReader.Read(dialog.FileName));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Ошибка загрузки");
                }
            }
        }

        private void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0) return;
            var dialog = new SaveFileDialog { Filter = "CSV-файл (*.csv)|*.csv", FileName = "Signal", DefaultExt = "csv" };
            if (dialog.ShowDialog() == true)
            {
                try
                {
                    SingleChannelSignalWriter.Write(_signals[_signals.Count - 1], dialog.FileName);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Ошибка сохранения");
                }
            }
        }

        private void FindCrossingsButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0)
            {
                MessageBox.Show("Нет построенных сигналов для анализа.", "Анализ пересечений");
                return;
            }

            if (!float.TryParse(ThresholdTextBox.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float threshold)
                || float.IsNaN(threshold) || float.IsInfinity(threshold))
            {
                MessageBox.Show("Введите корректное числовое значение порога.", "Ошибка ввода");
                return;
            }

            ClearAnalysis();
            var targetSignal = _signals[_signals.Count - 1];

            try
            {
                _analysisResult = _analyzer.Analyze(targetSignal, threshold);
                SummaryTextBlock.Text = $"Найдено пересечений: {_analysisResult.Markers.Count}";
                CounterSummaryTextBlock.Text = $"Вверх: {_counter.UpCount}, Вниз: {_counter.DownCount}";
            }
            catch (ArgumentException ex)
            {
                ClearAnalysis();
                MessageBox.Show(ex.Message, "Ошибка анализа");
            }

            SignalPlot.Refresh();
        }

        private void ClearMarkersButton_Click(object sender, RoutedEventArgs e)
        {
            ClearAnalysis();
            SignalPlot.Refresh();
        }

        private void SaveJournalButton_Click(object sender, RoutedEventArgs e)
        {
            if (_journal.Entries.Count == 0)
            {
                MessageBox.Show("Журнал пуст.", "Сохранение журнала");
                return;
            }

            var dialog = new SaveFileDialog { Filter = "Текстовый файл (*.txt)|*.txt", FileName = "MarkersJournal", DefaultExt = "txt" };
            if (dialog.ShowDialog() == true)
            {
                File.WriteAllLines(dialog.FileName, _journal.Entries);
            }
        }
    }
}
