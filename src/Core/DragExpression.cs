using System;
using System.Windows;

namespace DragonPet;

internal enum DragFace { None, Rebound, Caught, Dizzy }

internal sealed class DragExpression
{
    private const double DizzySpeed = 1875;
    private const double SampleInterval = .075;
    private const double MaxSampleInterval = .16;
    private const double FastDragRequired = 1;
    private const double DizzyAfterRelease = 2.5;

    private Point lastPoint;
    private double sampleTime, distanceTraveled, fastDuration;
    private bool caught;
    private double dizzyUntil = double.NegativeInfinity;

    internal void Press(Point point, double now, bool inRebound)
    {
        lastPoint = point;
        sampleTime = now;
        distanceTraveled = fastDuration = 0;
        caught = inRebound;
    }

    internal void Move(Point point, double now, double dpi, bool isDragging)
    {
        if (double.IsPositiveInfinity(dizzyUntil)) return;
        // Sum the cursor path so a fast back-and-forth gesture also counts at each turn.
        if (isDragging) distanceTraveled += (point - lastPoint).Length / dpi;
        lastPoint = point;
        double elapsed = now - sampleTime;
        if (elapsed < SampleInterval) return;
        fastDuration = elapsed <= MaxSampleInterval && distanceTraveled >= DizzySpeed * elapsed ? fastDuration + elapsed : 0;
        if (fastDuration >= FastDragRequired) dizzyUntil = double.PositiveInfinity;
        distanceTraveled = 0;
        sampleTime = now;
    }

    internal void Release(double now)
    {
        caught = false;
        if (double.IsPositiveInfinity(dizzyUntil)) dizzyUntil = now + DizzyAfterRelease;
    }

    internal DragFace At(double now, bool inRebound) =>
        now < dizzyUntil ? DragFace.Dizzy : caught ? DragFace.Caught : inRebound ? DragFace.Rebound : DragFace.None;

    internal double DizzyUntil => dizzyUntil;

    internal void Interrupt(double now)
    {
        dizzyUntil = double.NegativeInfinity;
        caught = false;
        fastDuration = distanceTraveled = 0;
        sampleTime = now;
    }
}
