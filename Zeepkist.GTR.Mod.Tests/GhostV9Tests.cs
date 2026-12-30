using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using ProtoBuf;
using TNRD.Zeepkist.GTR.Ghosting.Ghosts;
using TNRD.Zeepkist.GTR.Ghosting.Recording.Data;
using TNRD.Zeepkist.GTR.Ghosting.Readers;
using Xunit;

namespace Zeepkist.GTR.Mod.Tests;

public class GhostV9Tests
{
    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(12)]
    public void DevicePresenceAndCameraChangesSurviveEncoding(int? device)
    {
        var fixture = JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ghost-v8.json")));
        using var source = new MemoryStream(Convert.FromHexString((string)fixture["protobufHex"]));
        var header = Serializer.Deserialize<Ghost>(source);
        header.Version = 9;
        header.DeviceType = device;
        header.InitialFrame.CameraType = 1;
        header.DeltaFrames[0].CameraType = 0;
        using var wire = new MemoryStream();
        Serializer.Serialize(wire, header);
        wire.Position = 0;
        var decoded = Serializer.Deserialize<Ghost>(wire);
        Assert.Equal(device, decoded.DeviceType);
        Assert.Equal(1, decoded.InitialFrame.CameraType);
        Assert.Equal(0, decoded.DeltaFrames[0].CameraType);
        var reader = new V9Reader(null, NullLogger<V9Reader>.Instance);
        var frames = ((ICapturedFrames)reader.Read(wire.ToArray())).Frames;
        Assert.Equal(1, ((V6Ghost.Frame)frames.GetValue(0)).CameraType);
        Assert.Equal(0, ((V6Ghost.Frame)frames.GetValue(1)).CameraType);
        if (device == 3)
        {
            var expected = JObject.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "ghost-v9.json")));
            Assert.Equal((string)expected["protobufHex"], Convert.ToHexString(wire.ToArray()));
        }

        header.DeltaFrames[0].CameraType = null;
        using var unchanged = new MemoryStream();
        Serializer.Serialize(unchanged, header);
        var inherited = ((ICapturedFrames)reader.Read(unchanged.ToArray())).Frames;
        Assert.Equal(1, ((V6Ghost.Frame)inherited.GetValue(1)).CameraType);
    }
}
