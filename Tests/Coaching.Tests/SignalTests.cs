using System.Collections.Generic;
using SpeedrunGym.Events;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class SignalTests {
    [Fact]
    public void SplitRoutesValuesToMatchingObservers() {
        var source = new Signal<int>();
        var (even, odd) = source.Split(value => value % 2 == 0);
        var evenValues = new List<int>();
        var oddValues = new List<int>();
        even.Observe(evenValues.Add);
        odd.Observe(oddValues.Add);

        source.Emit(2);
        source.Emit(3);

        Assert.Equal(new[] { 2 }, evenValues);
        Assert.Equal(new[] { 3 }, oddValues);
    }
}
