using System;
using System.Collections.Generic;
using Shield.Core;
using Shield.UI;
using Xunit;

public class TrayFlowTests
{
    FakeRegistry reg = new FakeRegistry();
    Logger log = new Logger(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shield-t", "f.log"));
    Queue<string> answers = new Queue<string>();
    int asked;
    PasswordGate g; TrayFlow f;

    public TrayFlowTests()
    {
        g = new PasswordGate(reg, log, () => DateTime.Now);
        f = new TrayFlow(g, prompt => { asked++; return answers.Count > 0 ? answers.Dequeue() : null; }, log);
    }

    [Fact]
    public void Open_AsksPasswordEveryTime()
    {
        g.Set("p");
        answers.Enqueue("p"); answers.Enqueue("p");
        Assert.True(f.CanOpenWindow()); Assert.True(f.CanOpenWindow());
        Assert.Equal(2, asked);
    }

    [Fact]
    public void Open_Cancel_ReturnsFalse() { g.Set("p"); Assert.False(f.CanOpenWindow()); }

    [Fact]
    public void Disable_WrongPassword_ReturnsFalse()
    {
        g.Set("p");
        for (int i = 0; i < 5; i++) answers.Enqueue("x");
        Assert.False(f.CanDisable());
    }

    [Fact]
    public void Disable_WrongThenRight_ReturnsTrue()
    {
        g.Set("p"); answers.Enqueue("x"); answers.Enqueue("p");
        Assert.True(f.CanDisable());
    }

    [Fact]
    public void Exit_RequiresPassword()
    {
        g.Set("p");
        Assert.False(f.CanExit());
        answers.Enqueue("p");
        Assert.True(f.CanExit());
    }

    [Fact]
    public void FirstRun_AsksTwice_MismatchRejects()
    {
        answers.Enqueue("a"); answers.Enqueue("b");
        Assert.False(f.CanOpenWindow());
        Assert.False(g.IsSet);
    }

    [Fact]
    public void FirstRun_MatchingSetsPassword()
    {
        answers.Enqueue("a"); answers.Enqueue("a");
        Assert.True(f.CanOpenWindow());
        Assert.True(g.IsSet);
    }

    [Fact]
    public void FirstRun_EmptyRejected()
    {
        answers.Enqueue(""); answers.Enqueue("");
        Assert.False(f.CanOpenWindow());
        Assert.False(g.IsSet);
    }
}
