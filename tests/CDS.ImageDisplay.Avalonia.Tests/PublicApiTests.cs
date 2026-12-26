using System.Reflection;
using AwesomeAssertions;
using CDS.ImageDisplay.Display;
using CDS.ImageDisplay.OpenCv;

namespace CDS.ImageDisplay.Tests;

/// <summary>
/// Tests for parts of the public API that would be hard to change once apps use them.
/// </summary>
[TestClass]
public sealed class PublicApiTests
{
    [TestMethod]
    public void PixelValue_HasNoPublicConstructorOrDeconstruct()
    {
        typeof(PixelValue).GetConstructors().Should().BeEmpty();
        typeof(PixelValue).GetMethod("Deconstruct").Should().BeNull();
    }


    [TestMethod]
    public void UnshiftedPointConversions_AreNotPublic()
    {
        typeof(DrawingConversionExtensions).GetMethods()
            .Select(method => method.Name)
            .Should().NotContain(["ToDrawingPointF", "ToOpenCvPoint2f"]);
    }


    [TestMethod]
    public void MapImageToDisplay_AlignDefaultsToTopLeft()
    {
        ParameterInfo[] alignParameters = typeof(BitmapDisplayPanel).GetMethods()
            .Where(method => method.Name == nameof(BitmapDisplayPanel.MapImageToDisplay))
            .SelectMany(method => method.GetParameters())
            .Where(parameter => parameter.ParameterType == typeof(DisplayPixelAlign))
            .ToArray();

        alignParameters.Should().HaveCount(2);
        alignParameters.Should().OnlyContain(parameter =>
            parameter.HasDefaultValue && DisplayPixelAlign.TopLeft.Equals(parameter.DefaultValue));
    }


    [TestMethod]
    public void Control_DoesNotReferenceOpenCvSharp()
    {
        typeof(BitmapDisplayPanel).Assembly.GetReferencedAssemblies()
            .Should().NotContain(assembly => assembly.Name!.StartsWith("OpenCvSharp", StringComparison.Ordinal));
    }
}
