using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Model;

namespace TARA.Balancing;

public static class DestinationWeight
{
    public const string MetadataKey = "Weight";

    public static int Read(DestinationState destination)
    {
        if (destination.Model.Config.Metadata is not null &&
            destination.Model.Config.Metadata.TryGetValue(MetadataKey, out var raw) &&
            int.TryParse(raw, out var weight) &&
            weight is >= 1 and <= 100)
        {
            return weight;
        }

        return 1;
    }

    public static int Read(DestinationConfig config) =>
        config.Metadata is not null &&
        config.Metadata.TryGetValue(MetadataKey, out var raw) &&
        int.TryParse(raw, out var weight) &&
        weight is >= 1 and <= 100
            ? weight
            : 1;
}