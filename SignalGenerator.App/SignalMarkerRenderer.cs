using SignalProcessing.Core;
using System.Collections.Generic;

namespace SignalGenerator.App
{
    /// <summary>Отвечает за отображение и очистку маркеров пересечения на графике.</summary>
    public sealed class SignalMarkerRenderer
    {
        private readonly ScottPlot.WPF.WpfPlot _plot;
        private readonly List<ScottPlot.Plottables.VerticalLine> _lines =
            new List<ScottPlot.Plottables.VerticalLine>();

        public SignalMarkerRenderer(ScottPlot.WPF.WpfPlot plot)
        {
            _plot = plot ?? throw new System.ArgumentNullException(nameof(plot));
        }

        /// <summary>Добавляет вертикальные линии для маркеров результата анализа.</summary>
        public void Render(SignalAnalysisResult result)
        {
            if (result == null)
                throw new System.ArgumentNullException(nameof(result));

            Clear();
            foreach (SignalMarker marker in result.Markers)
            {
                double time = (double)marker.SampleIndex / result.Signal.Frequency;
                var line = _plot.Plot.Add.VerticalLine(time);
                line.LineWidth = 2;
                line.LineColor = marker.Direction == CrossingDirection.Up
                    ? ScottPlot.Color.FromHex("#00AA00")
                    : ScottPlot.Color.FromHex("#FF0000");
                _lines.Add(line);
            }
            _plot.Refresh();
        }

        /// <summary>Удаляет с графика все созданные этим рендерером маркеры.</summary>
        public void Clear()
        {
            foreach (var line in _lines)
                _plot.Plot.Remove(line);
            _lines.Clear();
        }
    }
}