using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Yarp.ReverseProxy.Configuration;

namespace TARA.Runtime.Configuration;

public static class ReverseProxyConfigParser
{
    public static (IReadOnlyList<RouteConfig> Routes, IReadOnlyList<ClusterConfig> Clusters) FromConfiguration(
        IConfigurationSection reverseProxySection)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            WriteSection(reverseProxySection, writer);
            writer.Flush();
        }

        stream.Position = 0;
        using var doc = JsonDocument.Parse(stream);
        return FromJson(doc.RootElement);
    }

    public static (IReadOnlyList<RouteConfig> Routes, IReadOnlyList<ClusterConfig> Clusters) FromJson(JsonElement reverseProxyRoot) =>
        FromJson(reverseProxyRoot, propertyNameCaseInsensitive: true);

    public static (IReadOnlyList<RouteConfig> Routes, IReadOnlyList<ClusterConfig> Clusters) FromJson(
        JsonElement reverseProxyRoot,
        bool propertyNameCaseInsensitive)
    {
        var serializerOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = propertyNameCaseInsensitive,
            ReadCommentHandling = JsonCommentHandling.Skip,
        };

        var routes = new List<RouteConfig>();
        if (reverseProxyRoot.TryGetProperty("Routes", out var routesElement))
        {
            foreach (var property in routesElement.EnumerateObject())
            {
                var route = property.Value.Deserialize<RouteConfig>(serializerOptions)
                    ?? throw new InvalidOperationException($"Route '{property.Name}' could not be deserialized.");
                routes.Add(route with { RouteId = property.Name });
            }
        }

        var clusters = new List<ClusterConfig>();
        if (reverseProxyRoot.TryGetProperty("Clusters", out var clustersElement))
        {
            foreach (var property in clustersElement.EnumerateObject())
            {
                var cluster = property.Value.Deserialize<ClusterConfig>(serializerOptions)
                    ?? throw new InvalidOperationException($"Cluster '{property.Name}' could not be deserialized.");
                clusters.Add(cluster with { ClusterId = property.Name });
            }
        }

        return (routes, clusters);
    }

    private static void WriteSection(IConfigurationSection section, Utf8JsonWriter writer)
    {
        var children = section.GetChildren().ToList();
        if (children.Count == 0)
        {
        if (section.Value is not null)
        {
            WriteScalar(section.Value, writer);
        }

        return;
        }

        if (children.All(child => int.TryParse(child.Key, out _)))
        {
            writer.WriteStartArray();
            foreach (var child in children.OrderBy(c => int.Parse(c.Key)))
            {
                var grandChildren = child.GetChildren().ToList();
                if (grandChildren.Count == 0)
                {
                if (child.Value is not null)
                {
                    WriteScalar(child.Value, writer);
                }

                    continue;
                }

                if (grandChildren.All(gc => gc.Value is not null && !gc.GetChildren().Any()))
                {
                    writer.WriteStartObject();
                    WriteObjectProperties(child, writer);
                    writer.WriteEndObject();
                }
                else
                {
                    WriteSection(child, writer);
                }
            }

            writer.WriteEndArray();
            return;
        }

        writer.WriteStartObject();
        WriteObjectProperties(section, writer);
        writer.WriteEndObject();
    }

    private static void WriteScalar(string value, Utf8JsonWriter writer, bool forceString = false)
    {
        if (!forceString &&
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
        {
            writer.WriteNumberValue(intValue);
            return;
        }

        if (bool.TryParse(value, out var boolValue))
        {
            writer.WriteBooleanValue(boolValue);
            return;
        }

        writer.WriteStringValue(value);
    }

    private static void WriteObjectProperties(IConfigurationSection section, Utf8JsonWriter writer)
    {
        var forceStringScalars = string.Equals(section.Key, "Metadata", StringComparison.OrdinalIgnoreCase);
        foreach (var child in section.GetChildren())
        {
            if (child.Value is not null && !child.GetChildren().Any())
            {
                writer.WritePropertyName(child.Key);
                var forceString = forceStringScalars ||
                    !string.Equals(child.Key, "Order", StringComparison.OrdinalIgnoreCase);
                WriteScalar(child.Value, writer, forceString);
                continue;
            }

            writer.WritePropertyName(child.Key);
            WriteSection(child, writer);
        }
    }
}