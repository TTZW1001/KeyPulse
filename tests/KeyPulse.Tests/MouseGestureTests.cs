using KeyPulse.Core;
using KeyPulse.Core.Events;
using KeyPulse.Core.Interfaces;
using KeyPulse.Core.Models;
using KeyPulse.Core.Statistics;
using KeyPulse.Infrastructure.Aggregation;
using KeyPulse.Infrastructure.Input;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KeyPulse.Tests;

public sealed class MouseGestureTests
{
    [Fact]
    public void InterleavedReplay_DoesNotReleaseAnotherDevicesHeldButton()
    {
        using var aggregator = Create();
        var parser = new RawMouseParser();
        var timestamp = DateTimeOffset.Now;
        var events = new List<InputEvent>();
        var position = Position(100, 100);

        void Send(ushort flag, IntPtr device, uint extra)
        {
            events.Clear();
            parser.Parse(0, flag, 0, 0, 0, timestamp, events, device, extra);
            foreach (var button in events.Cast<MouseButtonEvent>())
                aggregator.Record(button with { Position = position });
        }

        Send(RawMouseParser.RightDown, (IntPtr)1, 0);
        Send(RawMouseParser.LeftDown, (IntPtr)2, 0);
        Send(RawMouseParser.RightDown, IntPtr.Zero, 0x1603ABD9);
        Send(RawMouseParser.RightUp, IntPtr.Zero, 0x1603ABD9);
        Assert.Equal(0, aggregator.CaptureSnapshot().Mouse.Right);
        Send(RawMouseParser.LeftUp, (IntPtr)2, 0);
        Send(RawMouseParser.RightUp, (IntPtr)1, 0);
        Assert.Equal(1, aggregator.CaptureSnapshot().Mouse.Left);
        Assert.Equal(1, aggregator.CaptureSnapshot().Mouse.Right);
    }

    [Fact]
    public void MouseInc_RightClickReplay_CountsOnlyPhysicalClicks()
    {
        using var aggregator = Create();
        var parser = new RawMouseParser();
        var timestamp = DateTimeOffset.Now;
        var events = new List<InputEvent>();
        // Three observed clicks, each followed by MouseInc's injected pair.
        for (var i = 0; i < 3; i++)
        {
            parser.Parse(0, RawMouseParser.RightDown, 0, 0, 0, timestamp, events, (IntPtr)1, 0);
            parser.Parse(0, RawMouseParser.RightUp, 0, 0, 0, timestamp, events, (IntPtr)1, 0);
            parser.Parse(0, RawMouseParser.RightDown, 0, 0, 0, timestamp, events, IntPtr.Zero, 0x1603ABD9);
            parser.Parse(0, RawMouseParser.RightUp, 0, 0, 0, timestamp, events, IntPtr.Zero, 0x1603ABD9);
        }
        foreach (var button in events.Cast<MouseButtonEvent>())
            aggregator.Record(button with { Position = Position(100, 100) });

        Assert.Equal(3, aggregator.CaptureSnapshot().Mouse.Right);
        Assert.Equal(3, Assert.Single(aggregator.CaptureUnflushed().Pointer!.Clicks).Value);
        Assert.Equal(3, Assert.Single(aggregator.CaptureUnflushed().HourlyCounts).Value.MouseClickCount);
    }

    [Theory]
    [InlineData(RawMouseParser.LeftDown, RawMouseParser.LeftUp, MouseButton.Left)]
    [InlineData(RawMouseParser.RightDown, RawMouseParser.RightUp, MouseButton.Right)]
    [InlineData(RawMouseParser.MiddleDown, RawMouseParser.MiddleUp, MouseButton.Middle)]
    [InlineData(RawMouseParser.X1Down, RawMouseParser.X1Up, MouseButton.XButton1)]
    [InlineData(RawMouseParser.X2Down, RawMouseParser.X2Up, MouseButton.XButton2)]
    public void RawButtons_TwoRapidClicks_PreserveBothReleases(ushort down, ushort up, MouseButton button)
    {
        using var aggregator = Create();
        var timestamp = DateTimeOffset.Now;
        var position = Position(100, 100);
        for (var i = 0; i < 2; i++)
        {
            RecordRaw(aggregator, down, position, timestamp);
            RecordRaw(aggregator, up, position, timestamp);
        }

        var expected = button switch
        {
            MouseButton.Left => MouseTotals.Zero with { Left = 2 },
            MouseButton.Right => MouseTotals.Zero with { Right = 2 },
            MouseButton.Middle => MouseTotals.Zero with { Middle = 2 },
            MouseButton.XButton1 => MouseTotals.Zero with { XButton1 = 2 },
            MouseButton.XButton2 => MouseTotals.Zero with { XButton2 = 2 },
            _ => throw new ArgumentOutOfRangeException(nameof(button))
        };
        Assert.Equal(expected, aggregator.CaptureSnapshot().Mouse);
        Assert.Equal(2, Assert.Single(aggregator.CaptureUnflushed().Pointer!.Clicks).Value);
    }

    [Fact]
    public void RightGesture_ReturningToOrigin_IsIgnored_AndNextClickCounts()
    {
        using var aggregator = Create();
        var timestamp = DateTimeOffset.Now;
        var start = Position(100, 100);
        RecordRaw(aggregator, RawMouseParser.RightDown, start, timestamp);
        aggregator.Record(Move(Position(500, 400)) with { Timestamp = timestamp });
        RecordRaw(aggregator, RawMouseParser.RightUp, start, timestamp);
        Assert.Equal(0, aggregator.CaptureSnapshot().Mouse.Right);
        Assert.Empty(aggregator.CaptureUnflushed().Pointer!.Clicks);

        RecordRaw(aggregator, RawMouseParser.RightDown, start, timestamp);
        RecordRaw(aggregator, RawMouseParser.RightUp, start, timestamp);
        Assert.Equal(1, aggregator.CaptureSnapshot().Mouse.Right);
    }

    [Fact]
    public void RightButton_DuplicateTransitions_CompleteOnlyOneClick()
    {
        using var aggregator = Create();
        var timestamp = DateTimeOffset.Now;
        var position = Position(100, 100);
        foreach (var flag in new[] { RawMouseParser.RightDown, RawMouseParser.RightDown,
                                    RawMouseParser.RightUp, RawMouseParser.RightUp })
        {
            RecordRaw(aggregator, flag, position, timestamp);
        }
        Assert.Equal(1, aggregator.CaptureSnapshot().Mouse.Right);
    }

    private static void RecordRaw(InputAggregator aggregator, ushort flags, PointerPosition position, DateTimeOffset timestamp)
    {
        var events = new List<InputEvent>();
        new RawMouseParser().Parse(0, flags, 0, 0, 0, timestamp, events);
        var button = Assert.IsType<MouseButtonEvent>(Assert.Single(events));
        aggregator.Record(button with { Position = position });
    }

    [Fact]
    public void Click_IsCountedOnRelease_AtReleasePosition()
    {
        using var aggregator = Create();
        var start = Position(100, 100);
        var release = Position(101, 101);

        aggregator.Record(Button(MouseButtonAction.Down, start));
        Assert.Equal(0, aggregator.CaptureSnapshot().Mouse.Left);

        aggregator.Record(Button(MouseButtonAction.Up, release));

        Assert.Equal(1, aggregator.CaptureSnapshot().Mouse.Left);
        Assert.Equal(101, aggregator.CaptureUnflushed().Pointer!.Clicks.Single().Key.X);
        Assert.Equal(101, aggregator.CaptureUnflushed().Pointer!.Clicks.Single().Key.Y);
    }

    [Fact]
    public void DragBeyondSystemThreshold_DoesNotCountAsClick()
    {
        using var aggregator = Create();
        aggregator.Record(Button(MouseButtonAction.Down, Position(100, 100)));
        aggregator.Record(Move(Position(120, 100)));
        aggregator.Record(Button(MouseButtonAction.Up, Position(100, 100)));

        Assert.Equal(0, aggregator.CaptureSnapshot().Mouse.Left);
        Assert.Empty(aggregator.CaptureUnflushed().Pointer!.Clicks);
    }

    [Fact]
    public void MissingPair_DoesNotCreateClick_AndPauseResetsCandidate()
    {
        using var aggregator = Create();
        aggregator.Record(Button(MouseButtonAction.Up, Position(100, 100)));
        aggregator.Record(Button(MouseButtonAction.Down, Position(100, 100)));
        aggregator.SetState(TrackingState.Paused);
        aggregator.SetState(TrackingState.Running);
        aggregator.Record(Button(MouseButtonAction.Up, Position(100, 100)));

        Assert.Equal(0, aggregator.CaptureSnapshot().Mouse.Left);
    }

    [Fact]
    public void TwoCompletedClicks_CountTwice()
    {
        using var aggregator = Create();
        for (var i = 0; i < 2; i++)
        {
            aggregator.Record(Button(MouseButtonAction.Down, Position(100, 100)));
            aggregator.Record(Button(MouseButtonAction.Up, Position(100, 100)));
        }

        Assert.Equal(2, aggregator.CaptureSnapshot().Mouse.Left);
    }

    private static InputAggregator Create() =>
        new(new SilentCapture(), NullLogger<InputAggregator>.Instance, settings: new FakeSettings());

    private static MouseButtonEvent Button(MouseButtonAction action, PointerPosition position) => new()
    {
        Timestamp = DateTimeOffset.Now,
        Button = MouseButton.Left,
        Action = action,
        Position = position
    };

    private static MouseMoveEvent Move(PointerPosition position) => new()
    {
        Timestamp = DateTimeOffset.Now,
        DeltaX = 0,
        DeltaY = 0,
        Position = position
    };

    private static PointerPosition Position(int x, int y)
    {
        var monitor = new DisplayMonitor("display-1", 0, 0, 1920, 1080, 96, 96, true);
        var layout = new DisplayLayout("layout-1", 0, 0, 1920, 1080, [monitor]);
        return new PointerPosition(x, y, layout, monitor);
    }

    private sealed class SilentCapture : IInputCapture
    {
        public event EventHandler<InputEvent>? InputReceived { add { } remove { } }
        public bool IsListening => true;
        public string? Error => null;
        public Task StartAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task StopAsync() => Task.CompletedTask;
    }

    private sealed class FakeSettings : IUserSettings
    {
        public bool HideToTrayHintDismissed { get; set; }
        public ThemeMode Theme { get; set; }
        public KeyboardLayoutKind KeyboardLayout { get; set; }
        public bool KeyboardLayoutExplicitlyChosen { get; set; }
        public bool ShortcutStatsEnabled { get; set; } = true;
        public bool ScreenPositionStatsEnabled { get; set; } = true;
        public void Save() { }
    }
}
