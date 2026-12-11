using Microsoft.Win32;
using SignalProcessing.Core;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SignalGenerator.App
{
    public partial class MainWindow : Window
    {
        private readonly List<SingleChannelSignal> _signals = new List<SingleChannelSignal>();
        private ThresholdAnalyzer _analyzer;
        private CrossingCounterSubscriber _counter;
        private SignalJournalSubscriber _journal;
        private SignalMarkerRenderer _markerRenderer;
        private SignalAnalysisResult _analysisResult;

        public MainWindow()
        {
            InitializeComponent();

            SignalTypeComboBox.ItemsSource = Enum.GetValues(typeof(SignalType));
            SignalTypeComboBox.SelectedItem = SignalType.Sine;

            _markerRenderer = new SignalMarkerRenderer(WpfPlot1.Plot);
            _analyzer = new ThresholdAnalyzer();
            _counter = new CrossingCounterSubscriber();
            _journal = new SignalJournalSubscriber();

            // Подписки создаются один раз и только в конструкторе окна.
            _analyzer.MarkerDetected += ShowMarker;
            _analyzer.MarkerDetected += AppendMarkerRow;
            _analyzer.MarkerDetected += _counter.OnMarkerDetected;
            _analyzer.MarkerDetected += _journal.OnMarkerDetected;
        }

        private void SignalTypeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SinePanel == null || SignalTypeComboBox.SelectedItem == null)
                return;

            SignalType type = (SignalType)SignalTypeComboBox.SelectedItem;
            SinePanel.Visibility = type == SignalType.Sine ? Visibility.Visible : Visibility.Collapsed;
            LinePanel.Visibility = type == SignalType.Line ? Visibility.Visible : Visibility.Collapsed;
            NoisePanel.Visibility = type == SignalType.Noise ? Visibility.Visible : Visibility.Collapsed;
        }

        private static float ReadFloat(TextBox box, string fieldName)
        {
            float value;
            bool parsed = float.TryParse(box.Text, NumberStyles.Float,
                CultureInfo.CurrentCulture, out value);

            if (!parsed)
                parsed = float.TryParse(box.Text, NumberStyles.Float,
                    CultureInfo.InvariantCulture, out value);

            if (!parsed || float.IsNaN(value) || float.IsInfinity(value))
                throw new FormatException("Введите корректное конечное число: " + fieldName + ".");

            return value;
        }

        private GeneratorParameters ReadParameters(SignalType type)
        {
            switch (type)
            {
                case SignalType.Sine:
                    return new SineParameters
                    {
                        Period = ReadFloat(PeriodTextBox, "период"),
                        Phase = ReadFloat(PhaseTextBox, "фаза"),
                        Amplitude = ReadFloat(AmplitudeTextBox, "амплитуда")
                    };
                case SignalType.Line:
                    return new LineParameters
                    {
                        K = ReadFloat(KTextBox, "коэффициент k"),
                        B = ReadFloat(BTextBox, "свободный член b")
                    };
                case SignalType.Noise:
                    return new NoiseParameters
                    {
                        Range = ReadFloat(NoiseRangeTextBox, "диапазон шума")
                    };
                default:
                    throw new ArgumentOutOfRangeException(nameof(type), "Неизвестный тип сигнала.");
            }
        }

        private void GenerateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                float samplingRate = ReadFloat(SamplingRateTextBox, "частота дискретизации");
                float duration = ReadFloat(DurationTextBox, "длительность");
                var sampling = new SamplingParameters(samplingRate, duration);
                SignalType type = (SignalType)SignalTypeComboBox.SelectedItem;
                GeneratorParameters parameters = ReadParameters(type);
                ISignalGenerator generator = SignalGeneratorFactory.Create(parameters);
                AddSignal(generator.Generate(sampling));
                StatusText.Text = "Добавлена кривая. Всего кривых: " + _signals.Count;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка генерации",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void AddSignal(SingleChannelSignal signal)
        {
            ClearAnalysis();
            _signals.Add(signal);
            DrawSignals();
        }

        private void DrawSignals()
        {
            WpfPlot1.Plot.Clear();

            for (int signalIndex = 0; signalIndex < _signals.Count; signalIndex++)
            {
                SingleChannelSignal signal = _signals[signalIndex];
                if (signal.Data.Length == 0)
                    continue;

                double[] xs = Enumerable.Range(0, signal.Data.Length)
                    .Select(i => (double)i / signal.Frequency).ToArray();
                double[] ys = signal.Data.Select(value => (double)value).ToArray();
                var curve = WpfPlot1.Plot.Add.ScatterLine(xs, ys);
                curve.LegendText = "Сигнал " + (signalIndex + 1);
            }

            WpfPlot1.Plot.Axes.AutoScale();
            WpfPlot1.Refresh();
        }

        private void SumButton_Click(object sender, RoutedEventArgs e)
        {
            ApplyCurveOperation(() => SignalOperations.Sum(_signals));
        }

        private void ConcatButton_Click(object sender, RoutedEventArgs e)
        {
            ApplyCurveOperation(() => SignalOperations.Concat(_signals));
        }

        private void ApplyCurveOperation(Func<SingleChannelSignal> operation)
        {
            try
            {
                SingleChannelSignal result = operation();
                AddSignal(result);
                StatusText.Text = "Результат операции добавлен как новая кривая.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка операции",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void FilterButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0)
            {
                MessageBox.Show("Сначала добавьте сигнал.", "Фильтрация");
                return;
            }

            try
            {
                int windowSize;
                if (!int.TryParse(FilterWindowTextBox.Text, NumberStyles.Integer,
                    CultureInfo.CurrentCulture, out windowSize))
                    throw new FormatException("Введите целый размер окна фильтра.");

                SingleChannelSignal source = _signals[_signals.Count - 1];
                float[] filtered = OfflineFilter.Filter(source.Data, windowSize);
                ClearAnalysis();
                _signals[_signals.Count - 1] =
                    new SingleChannelSignal(filtered, source.Frequency);
                DrawSignals();
                StatusText.Text = "Последняя кривая отфильтрована.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка фильтрации",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void ResampleButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0)
            {
                MessageBox.Show("Сначала добавьте сигнал.", "Изменение частоты");
                return;
            }

            try
            {
                float newFrequency = ReadFloat(NewFrequencyTextBox, "новая частота");
                SingleChannelSignal source = _signals[_signals.Count - 1];
                SingleChannelSignal resampled = Resampler.Resample(source, newFrequency);
                ClearAnalysis();
                _signals[_signals.Count - 1] = resampled;
                DrawSignals();
                StatusText.Text = "Частота последней кривой изменена.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка изменения частоты",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void RemoveLastButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0)
                return;

            ClearAnalysis();
            _signals.RemoveAt(_signals.Count - 1);
            DrawSignals();
            StatusText.Text = "Последняя кривая удалена. Осталось: " + _signals.Count;
        }

        private void AnalyzeButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0)
            {
                MessageBox.Show("Сначала добавьте или загрузите сигнал.", "Анализ");
                return;
            }

            float threshold;
            try
            {
                // Проверяем ввод до очистки: при ошибке прежняя разметка сохраняется.
                threshold = ReadFloat(ThresholdTextBox, "порог");
            }
            catch (FormatException ex)
            {
                MessageBox.Show(ex.Message, "Некорректный порог",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            ClearAnalysis();
            try
            {
                SingleChannelSignal signal = _signals[_signals.Count - 1];
                _analysisResult = _analyzer.Analyze(signal, threshold);
                MarkerSummaryText.Text = string.Format(
                    CultureInfo.CurrentCulture,
                    "Найдено пересечений: {0}; вверх: {1}; вниз: {2}",
                    _analysisResult.Markers.Count, _counter.UpCount, _counter.DownCount);
                StatusText.Text = "Анализ последней кривой завершён.";
            }
            catch (ArgumentException ex)
            {
                ClearAnalysis();
                MessageBox.Show(ex.Message, "Ошибка анализа",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            WpfPlot1.Refresh();
        }

        private void ShowMarker(object sender, MarkerDetectedEventArgs e)
        {
            _markerRenderer.AddMarker(e.Time, e.Value, e.Marker.Direction);
        }

        private void AppendMarkerRow(object sender, MarkerDetectedEventArgs e)
        {
            string direction = e.Marker.Direction == CrossingDirection.Up ? "вверх" : "вниз";
            MarkersListBox.Items.Add(string.Format(
                CultureInfo.CurrentCulture, "{0:F3} с; {1}; {2}",
                e.Time, e.Value, direction));
        }

        private void ClearAnalysis()
        {
            if (_markerRenderer != null)
                _markerRenderer.ClearMarkers();

            MarkersListBox.Items.Clear();
            MarkerSummaryText.Text = "Маркеры не найдены";
            _analysisResult = null;

            if (_counter != null)
                _counter.Reset();
            if (_journal != null)
                _journal.Reset();
        }

        private void ClearAnalysisButton_Click(object sender, RoutedEventArgs e)
        {
            ClearAnalysis();
            WpfPlot1.Refresh();
            StatusText.Text = "Маркеры и результаты анализа очищены.";
        }

        private void SaveSignalButton_Click(object sender, RoutedEventArgs e)
        {
            if (_signals.Count == 0)
            {
                MessageBox.Show("Нет сигнала для сохранения.", "Сохранение");
                return;
            }

            var dialog = new SaveFileDialog
            {
                Filter = "CSV (*.csv)|*.csv",
                FileName = "signal.csv"
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    SingleChannelSignalWriter.Write(_signals[_signals.Count - 1], dialog.FileName);
                    StatusText.Text = "Последний сигнал сохранён.";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Ошибка сохранения",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        private void LoadSignalButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Filter = "CSV (*.csv)|*.csv",
                CheckFileExists = true
            };

            if (dialog.ShowDialog() == true)
            {
                try
                {
                    SingleChannelSignal loaded = SingleChannelSignalReader.Read(dialog.FileName);
                    AddSignal(loaded);
                    StatusText.Text = "Сигнал загружен как новая кривая. Всего: " + _signals.Count;
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Ошибка загрузки",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }
    }
}