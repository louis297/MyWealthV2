using MyWealthV2.Infrastructure.Data.RichSeeding;
using NUnit.Framework;
using Shouldly;

namespace MyWealthV2.Application.UnitTests.Hosting;

// rich-demo-seed R1: webapi runs the rich seed only when its first argument is exactly --seed-rich.
public class RichSeedArgumentTests
{
    [Test]
    public void FirstArgument_IsDetected()
    {
        RichSeed.IsRequested(["--seed-rich"]).ShouldBeTrue();
        RichSeed.IsRequested(["--seed-rich", "--urls", "http://localhost:5000"]).ShouldBeTrue();
    }

    [TestCase]
    [TestCase("--healthcheck")]
    [TestCase("--seed-demo")]
    [TestCase("--urls", "--seed-rich")]
    [TestCase("--SEED-RICH")]
    [TestCase("--seed-rich=true")]
    [TestCase("seed-rich")]
    public void AnythingElse_IsNotDetected(params string[] args)
    {
        RichSeed.IsRequested(args).ShouldBeFalse();
    }
}
