using HelioBreeze.Contracts;
using HelioBreeze.Device;
using HelioBreeze.Device.Discovery;
using HelioBreeze.Device.Simulation;

namespace HelioBreeze.Device.Tests;

public sealed class DiscoveryTests
{
    [Fact]
    public async Task Discover_IdentifiesUnitBehindEasyControlsWebServer()
    {
        await using var modbus = new FakeEasyControlsServer(new SimulatedEasyControls(TimeProvider.System));
        await using var web = new FakeWebServer("easyControls Webserver");

        var units = await Discovery(modbus, web).DiscoverAsync(["127.0.0.1/32"], CancellationToken.None);

        Assert.Equal(new UnitIdentity("127.0.0.1", "KWL EC 500W R", "2.27"), Assert.Single(units));
    }

    [Fact]
    public async Task Discover_NeverSendsModbusToOtherDevices()
    {
        await using var modbus = new FakeEasyControlsServer(new SimulatedEasyControls(TimeProvider.System));
        await using var web = new FakeWebServer("SolarInverter/1.0");

        var units = await Discovery(modbus, web).DiscoverAsync(["127.0.0.1/32"], CancellationToken.None);

        Assert.Empty(units);
        Assert.Equal(0, modbus.Requests);
    }

    [Fact]
    public void ExpandHosts_SkipsNetworkAndBroadcastAndRejectsLargeSubnets()
    {
        Assert.Equal(["192.168.50.1", "192.168.50.2"], Subnets.ExpandHosts(["192.168.50.0/30"]).Select(a => a.ToString()));
        Assert.Throws<ArgumentException>(() => Subnets.ExpandHosts(["10.0.0.0/21"]));
    }

    private static HeliosDiscovery Discovery(FakeEasyControlsServer modbus, FakeWebServer web) =>
        new(new HeliosConnectionOptions(modbus.Port, RequestTimeout: TimeSpan.FromSeconds(2)), new DiscoveryOptions(web.Port));
}
