using AppScaffolding;
using NuGet.Versioning;

namespace LibationUiBase.Tests;

[TestClass]
public class ReleaseSelectionTests
{
	private static ReleaseCandidate Rel(string version, bool? isPrerelease = null, bool isDraft = false)
	{
		var parsed = NuGetVersion.Parse(version);
		return new ReleaseCandidate(parsed, isPrerelease ?? parsed.IsPrerelease, isDraft);
	}

	[TestMethod]
	public void Newer_patch_published_first_does_not_shadow_higher_prerelease()
	{
		// Simulate GitHub returning 14.3.7 first (most recently published) before 14.6.0-rc.3.
		ReleaseCandidate[] candidates =
		[
			Rel("14.3.7"),
			Rel("14.6.0-rc.3"),
			Rel("14.6.0-rc.2"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.6.0-rc.2"), includePreRelease: true);

		Assert.AreEqual(1, result.SelectedIndex);
		Assert.IsNull(result.NewerPreReleaseVersion);
	}

	[TestMethod]
	public void Prerelease_user_sees_newer_same_line_prerelease_without_opting_in()
	{
		ReleaseCandidate[] candidates =
		[
			Rel("14.3.7"),
			Rel("14.6.0-rc.3"),
			Rel("14.7.0-alpha1"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.6.0-rc.2"), includePreRelease: false);

		Assert.AreEqual(1, result.SelectedIndex);
		Assert.IsNull(result.NewerPreReleaseVersion);
	}

	[TestMethod]
	public void Prerelease_user_upgrades_to_matching_final_release()
	{
		ReleaseCandidate[] candidates =
		[
			Rel("14.6.0"),
			Rel("14.6.0-rc.3"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.6.0-rc.3"), includePreRelease: false);

		Assert.AreEqual(0, result.SelectedIndex);
		Assert.IsNull(result.NewerPreReleaseVersion);
	}

	[TestMethod]
	public void Prerelease_user_does_not_jump_to_next_prerelease_line_but_gets_hint()
	{
		ReleaseCandidate[] candidates =
		[
			Rel("14.3.7"),
			Rel("14.6.0-rc.3"),
			Rel("14.7.0-alpha1"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.6.0-rc.3"), includePreRelease: false);

		Assert.IsNull(result.SelectedIndex);
		Assert.AreEqual(NuGetVersion.Parse("14.7.0-alpha1"), result.NewerPreReleaseVersion);
	}

	[TestMethod]
	public void Stable_user_is_up_to_date_but_gets_hint_when_newer_prerelease_exists()
	{
		ReleaseCandidate[] candidates =
		[
			Rel("14.3.7"),
			Rel("14.6.0-rc.3"),
			Rel("14.6.0-rc.2"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.3.7"), includePreRelease: false);

		Assert.IsNull(result.SelectedIndex);
		Assert.AreEqual(NuGetVersion.Parse("14.6.0-rc.3"), result.NewerPreReleaseVersion);
	}

	[TestMethod]
	public void Stable_user_with_prerelease_enabled_gets_highest_prerelease()
	{
		ReleaseCandidate[] candidates =
		[
			Rel("14.3.7"),
			Rel("14.6.0-rc.3"),
			Rel("14.6.0-rc.2"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.3.7"), includePreRelease: true);

		Assert.AreEqual(1, result.SelectedIndex);
		Assert.IsNull(result.NewerPreReleaseVersion);
	}

	[TestMethod]
	public void No_prerelease_hint_when_stable_upgrade_is_already_available()
	{
		ReleaseCandidate[] candidates =
		[
			Rel("14.3.7"),
			Rel("14.6.0-rc.3"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.3.6"), includePreRelease: false);

		Assert.AreEqual(0, result.SelectedIndex);
		Assert.IsNull(result.NewerPreReleaseVersion);
	}

	[TestMethod]
	public void Drafts_and_prerelease_flag_mismatches_are_ignored()
	{
		ReleaseCandidate[] candidates =
		[
			Rel("14.6.0-rc.4", isDraft: true),
			Rel("14.6.0-rc.3", isPrerelease: false),
			Rel("14.3.7", isPrerelease: true),
			Rel("14.3.7"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.3.6"), includePreRelease: true);

		Assert.AreEqual(3, result.SelectedIndex);
		Assert.IsNull(result.NewerPreReleaseVersion);
	}

	[TestMethod]
	public void Up_to_date_with_no_newer_prerelease_returns_empty_result()
	{
		ReleaseCandidate[] candidates =
		[
			Rel("14.6.0"),
			Rel("14.6.0-rc.3"),
		];

		var result = LibationScaffolding.SelectLatestRelease(candidates, NuGetVersion.Parse("14.6.0"), includePreRelease: false);

		Assert.IsNull(result.SelectedIndex);
		Assert.IsNull(result.NewerPreReleaseVersion);
	}
}
