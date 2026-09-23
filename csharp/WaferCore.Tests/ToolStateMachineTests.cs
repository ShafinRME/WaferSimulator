using WaferCore;
using Xunit;

namespace WaferCore.Tests;

public class ToolStateMachineTests
{
    [Fact]
    public void StartsInIdle()
    {
        var machine = new ToolStateMachine();
        Assert.Equal(ToolState.Idle, machine.State);
    }

    [Fact]
    public void IdleToRunning_IsAllowed()
    {
        var machine = new ToolStateMachine();
        bool ok = machine.TryTransition(ToolState.Running);

        Assert.True(ok);
        Assert.Equal(ToolState.Running, machine.State);
    }

    [Fact]
    public void IdleToPaused_IsRejected()
    {
        var machine = new ToolStateMachine();
        bool ok = machine.TryTransition(ToolState.Paused);

        Assert.False(ok);
        Assert.Equal(ToolState.Idle, machine.State);   // state must NOT change on a rejected transition
    }

    [Fact]
    public void AlarmToRunning_IsRejected_MustResetFirst()
    {
        var machine = new ToolStateMachine();
        machine.TryTransition(ToolState.Running);
        machine.TryTransition(ToolState.Alarm);

        bool ok = machine.TryTransition(ToolState.Running);

        Assert.False(ok);
        Assert.Equal(ToolState.Alarm, machine.State);
    }

    [Fact]
    public void AlarmToIdle_IsAllowed_Reset()
    {
        var machine = new ToolStateMachine();
        machine.TryTransition(ToolState.Running);
        machine.TryTransition(ToolState.Alarm);

        bool ok = machine.TryTransition(ToolState.Idle);

        Assert.True(ok);
        Assert.Equal(ToolState.Idle, machine.State);
    }

    [Fact]
    public void PauseThenResume_ReturnsToRunning()
    {
        var machine = new ToolStateMachine();
        machine.TryTransition(ToolState.Running);
        machine.TryTransition(ToolState.Paused);

        bool ok = machine.TryTransition(ToolState.Running);

        Assert.True(ok);
        Assert.Equal(ToolState.Running, machine.State);
    }

    [Fact]
    public void StateChangedEvent_FiresOnlyOnLegalTransition()
    {
        var machine = new ToolStateMachine();
        int eventCount = 0;
        ToolState? lastNew = null;

        machine.StateChanged += (s, e) =>
        {
            eventCount++;
            lastNew = e.NewState;
        };

        machine.TryTransition(ToolState.Paused);   // illegal: no event expected
        machine.TryTransition(ToolState.Running);  // legal: one event expected

        Assert.Equal(1, eventCount);
        Assert.Equal(ToolState.Running, lastNew);
    }

    [Theory]
    [InlineData(ToolState.Idle, ToolState.Running, true)]
    [InlineData(ToolState.Idle, ToolState.Alarm, false)]
    [InlineData(ToolState.Running, ToolState.Idle, true)]
    [InlineData(ToolState.Paused, ToolState.Alarm, true)]
    public void CanTransitionTo_MatchesExpectedRules(ToolState from, ToolState to, bool expected)
    {
        var machine = new ToolStateMachine();
        if (from != ToolState.Idle)
        {
            // Drive the machine into the "from" state first (Idle -> Running -> from)
            machine.TryTransition(ToolState.Running);
            if (from != ToolState.Running)
                machine.TryTransition(from);
        }

        bool actual = machine.CanTransitionTo(to);
        Assert.Equal(expected, actual);
    }
}