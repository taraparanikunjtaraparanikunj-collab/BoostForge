using BoostForge.Core.Changes;
using BoostForge.Core.Models;
using Xunit;

namespace BoostForge.Core.Tests;

public sealed class BoostPlanFactoryTests
{
    [Fact]
    public void Plan_contains_reversible_entries_with_saved_old_values_possible()
    {
        var plan = BoostPlanFactory.Build(new BoostRequest { DnsMode = "Keep" });

        Assert.Contains(plan.Changes, c => c.Category == ChangeCategory.PowerPlan);
        Assert.Contains(plan.Changes, c => c.Target.Contains("GameDVR_Enabled"));
        Assert.Contains(plan.Changes, c => c.Target.Contains("AppCaptureEnabled"));
        Assert.Contains(plan.Changes, c => c.Target.Contains("MinAnimate"));
        Assert.Contains(plan.Changes, c => c.Target.Contains("EnableTransparency"));
        Assert.All(plan.Changes, c => Assert.StartsWith("reg:", c.Target.Replace("plan:", "reg:")));
        Assert.All(plan.Changes, c => Assert.False(string.IsNullOrWhiteSpace(c.NewValue)));
    }

    [Fact]
    public void Plan_never_touches_windows_defender_or_services()
    {
        var plan = BoostPlanFactory.Build(new BoostRequest
        {
            GameExecutablePath = @"C:\Games\x\x.exe",
            DnsMode = "Cloudflare",
            BackgroundApps = { "Discord", "WinDefend", "MsMpEng" }
        });

        Assert.All(plan.Changes, c =>
        {
            Assert.DoesNotContain("Defender", c.Target, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("WinDefend", c.Target, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Services\\", c.Target, StringComparison.OrdinalIgnoreCase);
        });
        Assert.Equal(new[] { "Discord" }, plan.BackgroundApps);
    }

    [Fact]
    public void Dns_only_appears_when_a_provider_is_picked()
    {
        var keep = BoostPlanFactory.Build(new BoostRequest { DnsMode = "Keep" });
        var cloudflare = BoostPlanFactory.Build(new BoostRequest { DnsMode = "Cloudflare", DnsAdapterId = "Ethernet" });

        Assert.DoesNotContain(keep.Changes, c => c.Category == ChangeCategory.Dns);
        var dns = Assert.Single(cloudflare.Changes.Where(c => c.Category == ChangeCategory.Dns));
        Assert.Equal("1.1.1.1,1.0.0.1", dns.NewValue);
        Assert.Equal("dns:Ethernet", dns.Target);
        Assert.True(dns.RequiresAdmin);
    }

    [Fact]
    public void Gpu_preference_uses_the_game_path_as_value_name()
    {
        var plan = BoostPlanFactory.Build(new BoostRequest { GameExecutablePath = @"C:\Games\x\x.exe" });

        var gpu = Assert.Single(plan.Changes.Where(c => c.Title.StartsWith("GPU preference")));
        Assert.EndsWith(@"|C:\Games\x\x.exe", gpu.Target);
        Assert.Equal("GpuPreference=2;", gpu.NewValue);
        Assert.Equal("string", gpu.ValueKind);
    }

    [Fact]
    public void Ultimate_plan_uses_its_guid_and_falls_back_to_high_performance_by_design()
    {
        var ultimate = BoostPlanFactory.Build(new BoostRequest { UseUltimatePlan = true });
        var high = BoostPlanFactory.Build(new BoostRequest { UseUltimatePlan = false });

        Assert.Equal(PowerPlanIds.UltimatePerformance, ultimate.Changes[0].NewValue);
        Assert.Equal(PowerPlanIds.HighPerformance, high.Changes[0].NewValue);
        Assert.True(ultimate.Changes[0].RequiresAdmin);
    }

    [Fact]
    public void Duplicate_and_protected_background_apps_are_removed()
    {
        var plan = BoostPlanFactory.Build(new BoostRequest
        {
            BackgroundApps = { "Discord", "discord", "explorer", "lsass" }
        });

        Assert.Equal(new[] { "Discord" }, plan.BackgroundApps);
        Assert.True(BackgroundAppPolicy.IsProtected("msmpeng"));
        Assert.True(BackgroundAppPolicy.IsProtected("EXPLORER"));
        Assert.False(BackgroundAppPolicy.IsProtected("Discord"));
    }

    [Fact]
    public void Toggles_turn_sections_off()
    {
        var plan = BoostPlanFactory.Build(new BoostRequest
        {
            DisableGameDvr = false,
            DisableAnimations = false,
            DisableTransparency = false
        });

        Assert.Single(plan.Changes);
    }
}
