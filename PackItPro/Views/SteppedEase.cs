// PackItPro/Views/SteppedEase.cs
using Avalonia.Animation.Easings;
using System;

namespace PackItPro.Views
{
    /// <summary>
    /// Another easing in a few steps. For animations that never end: the window is only drawn again when a value changes, and
    /// without a graphics card every drawing costs processor time (the pulse took two cores before).
    /// </summary>
    public class SteppedEase : Easing
    {
        public int Steps { get; set; } = 20;
        public Easing Of { get; set; } = new LinearEasing();

        public override double Ease(double progress) => Math.Round(Of.Ease(progress) * Steps) / Steps;
    }
}
