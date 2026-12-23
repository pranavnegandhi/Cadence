using Notadesigner.Approximato.Core;
using Notadesigner.Approximato.Data;
using Notadesigner.Approximato.Messaging.Contracts;
using Notadesigner.Approximato.Windows;
using System.Reflection;

namespace Notadesigner.Approximato.Tests;

public class AssemblyInfoTests
{
    private static readonly Assembly Application = typeof(MainForm).Assembly;

    [Theory]
    [InlineData(typeof(StateHost))]
    [InlineData(typeof(Database))]
    [InlineData(typeof(IConsumer))]
    public void EveryLibraryHasTheSameVersionAsTheApplication(Type type)
    {
        Assert.Equal(Application.GetName().Version, type.Assembly.GetName().Version);
        Assert.Equal(GetInformationalVersion(Application), GetInformationalVersion(type.Assembly));
    }

    [Fact]
    public void AboutTextIsReadable()
    {
        Assert.Equal("Cadence – Time Manager for Windows", Application.GetCustomAttribute<AssemblyTitleAttribute>()?.Title);
        Assert.Equal("Copyright © Pranav Negandhi", Application.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright);
    }

    private static string? GetInformationalVersion(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
}
