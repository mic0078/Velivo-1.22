using System;
using Velivo;
using Xunit;

public class ProcesorTests
{
    [Fact]
    public void ProcentLiczonyNaWszystkieRdzenie()
    {
        Assert.Equal(25, MainWindow.CpuPercent(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(2), 4), 3);   // 1 rdzen z 4
        Assert.Equal(100, MainWindow.CpuPercent(TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(2), 4), 3);  // wszystkie rdzenie
        Assert.Equal(0, MainWindow.CpuPercent(TimeSpan.FromSeconds(1), TimeSpan.Zero, 4));                 // brak odstepu
        Assert.Equal(0, MainWindow.CpuPercent(TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(2), 4));      // proces podmieniony
        Assert.Equal(100, MainWindow.CpuPercent(TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(2), 4));    // nie wiecej niz 100%
    }
}
