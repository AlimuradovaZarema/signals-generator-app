using System;
using System.Collections.Generic;

namespace SignalGenerator.App
{
    /// <summary>Отвечает за графические маркеры пересечений порога.</summary>
    public sealed class SignalMarkerRenderer
    {
        private readonly ScottPlot.Plot _plot;
        private readonly List<ScottPlot.Plottables.Marker> _markers =
            new List<ScottPlot.Plottables.Marker>();

        /// <summary>Создаёт средство отображения маркеров для указанного графика.</summary>
        /// <param name="plot">График ScottPlot, на котором отображаются сигналы.</param>
        /// <exception cref="ArgumentNullException">Выбрасывается, если plot равен null.</exception>
        public SignalMarkerRenderer(ScottPlot.Plot plot)
        {
            _plot = plot ?? throw new ArgumentNullException(nameof(plot));
        }

        /// <summary>Добавляет точечный маркер в координатах сигнала.</summary>
        /// <param name="time">Время отсчёта, с.</param>
        /// <param name="value">Значение сигнала в отсчёте.</param>
        /// <param name="direction">Направление пересечения порога.</param>
        public void AddMarker(float time, float value, SignalProcessing.Core.CrossingDirection direction)
        {
            ScottPlot.Plottables.Marker marker =
                _plot.Add.Marker(time, value, ScottPlot.MarkerShape.FilledCircle);
            marker.MarkerSize = 9;
            marker.MarkerFillColor = direction == SignalProcessing.Core.CrossingDirection.Up
                ? ScottPlot.Color.FromHex("#00AA00")
                : ScottPlot.Color.FromHex("#FF0000");
            marker.MarkerLineColor = marker.MarkerFillColor;
            marker.LineWidth = 1;
            _markers.Add(marker);
        }

        /// <summary>Удаляет только маркеры, созданные этим объектом.</summary>
        public void ClearMarkers()
        {
            foreach (ScottPlot.Plottables.Marker marker in _markers)
                _plot.Remove(marker);

            _markers.Clear();
        }
    }
}