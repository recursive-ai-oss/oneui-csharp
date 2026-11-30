using Xunit;

namespace OneUI.Generators.Tests;

public class Smoke
{
    [Fact]
    public void Dump()
    {
        Gen.Result r = Gen.Run("public partial class Comp { [State] public partial int Count { get; set; } void Inc() => Count++; }",
            "<button on:click=\"Inc\" class=\"a {Count}\">Clicked {Count}</button>\n<template if=\"{Count > 1}\"><b>big</b></template>");
        Console.WriteLine(r.Source);
        foreach (Microsoft.CodeAnalysis.Diagnostic d in r.Diagnostics.Concat(r.CompileErrors))
        {
            Console.WriteLine(d);
        }
    }
}
