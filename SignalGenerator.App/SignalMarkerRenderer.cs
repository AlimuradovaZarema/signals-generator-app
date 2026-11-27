using System;
using System.Collections.Generic;
using ScottPlot;
using SignalProcessing.Core;

namespace SignalGenerator.App
{
    public sealed class SignalMarkerRenderer
    {
        private readonly Plot _plot;
        private readonly List<IPlottable> _markers = new List<IPlottable>();

        public SignalMarkerRenderer(Plot plot)
        {
            _plot = plot ?? throw new ArgumentNullException(nameof(plot));
        }

        public void AddMarker(float time, float value, CrossingDirection direction)
        {
            var marker = _plot.Add.Marker(time, value);
            marker.MarkerSize = 9;
            marker.Color = direction == CrossingDirection.Up
                ? ScottPlot.Color.FromHex("#16A34A")
                : ScottPlot.Color.FromHex("#DC2626");
            _markers.Add(marker);
        }

        public void ClearMarkers()
        {
            foreach (var marker in _markers)
            {
                _plot.Remove(marker);
            }
            _markers.Clear();
        }
    }
}
