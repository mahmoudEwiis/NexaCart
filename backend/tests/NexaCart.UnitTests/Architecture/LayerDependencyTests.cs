using System.Xml.Linq;

namespace NexaCart.UnitTests.Architecture;

/// <summary>Keeps project references pointing inwards, towards the domain.</summary>
public class LayerDependencyTests
{
    [Theory]
    [InlineData("Domain")]
    [InlineData("Application", "Domain")]
    [InlineData("Infrastructure", "Application")]
    [InlineData("API", "Application", "Infrastructure")]
    public void Layer_references_only_its_allowed_layers(string layer, params string[] allowed)
    {
        var name = $"NexaCart.{layer}";
        var project = XDocument.Load(Path.Combine(FindBackendRoot(), "src", name, $"{name}.csproj"));

        var references = project.Descendants("ProjectReference")
            .Select(reference => reference.Attribute("Include")!.Value.Replace('\\', '/'))
            .Select(path => Path.GetFileNameWithoutExtension(path))
            .Order();

        Assert.Equal(allowed.Select(allowedLayer => $"NexaCart.{allowedLayer}").Order(), references);
    }

    private static string FindBackendRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "NexaCart.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("NexaCart.sln was not found.");
    }
}
