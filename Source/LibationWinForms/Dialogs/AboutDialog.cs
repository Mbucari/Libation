using LibationFileManager;
using LibationUiBase;
using NuGet.Versioning;
using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LibationWinForms.Dialogs;

public partial class AboutDialog : Form
{
	public AboutDialog()
	{
		InitializeComponent();
		this.SetLibationIcon();
		releaseNotesLbl.Text = $"Libation {AppScaffolding.LibationScaffolding.Variety} v{AppScaffolding.LibationScaffolding.BuildVersion}";

		foreach (var contributor in LibationContributor.PrimaryContributors)
		{
			var label = new LinkLabel { Tag = contributor, Text = contributor.Name, AutoSize = true };
			label.LinkClicked += ContributorLabel_LinkClicked;
			label.SetLinkLabelColors();
			label.Font = new System.Drawing.Font(label.Font, System.Drawing.FontStyle.Bold);
			var type = new Label { AutoSize = true, Text = $" ({contributor.Type})" };
			additionalPeopleFlow.Controls.Add(label);
			additionalPeopleFlow.Controls.Add(type);
			additionalPeopleFlow.SetFlowBreak(type, true);
		}

		var additionalLbl = new Label { AutoSize = true, Text = "Additional Contributions by:", Margin = new Padding(3, 8, 0, 3) };
		additionalPeopleFlow.Controls.Add(additionalLbl);
		additionalPeopleFlow.SetFlowBreak(additionalLbl, true);

		foreach (var contributor in LibationContributor.AdditionalContributors)
		{
			var label = new LinkLabel { Tag = contributor, Text = contributor.Name, AutoSize = true };
			label.LinkClicked += ContributorLabel_LinkClicked;
			label.SetLinkLabelColors();
			additionalPeopleFlow.Controls.Add(label);
		}
		releaseNotesLbl.SetLinkLabelColors();
		getLibationLbl.SetLinkLabelColors();
		donateLbl.SetLinkLabelColors();

		var toolTip = new ToolTip();
		toolTip.SetToolTip(releaseNotesLbl, "View Release Notes");
		includePreReleaseCbox.Checked = false;
		toolTip.SetToolTip(includePreReleaseCbox, "Include pre-release versions (alphas, betas, and release candidates) for this check without changing Settings.");
	}

	private void ContributorLabel_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e)
	{
		if (sender is LinkLabel lbl && lbl.Tag is LibationContributor contributor)
		{
			Dinah.Core.Go.To.Url(contributor.Link.AbsoluteUri);
			e.Link?.Visited = true;
		}
	}

	private void releaseNotesLbl_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
		=> Dinah.Core.Go.To.Url($"{AppScaffolding.LibationScaffolding.RepositoryUrl}/releases/tag/v{AppScaffolding.LibationScaffolding.BuildVersion.ToVersionString()}");

	private async void checkForUpgradeBtn_Click(object sender, EventArgs e)
	{
		var form1 = Owner as Form1;
		var upgrader = new Upgrader();
		upgrader.DownloadBegin += (_, _) => form1?.Invoke(() => form1.upgradeLbl.Visible = form1.upgradePb.Visible = true);
		upgrader.DownloadProgress += (_, e) => form1?.Invoke(() => form1.upgradePb.Value = int.Max(0, int.Min(100, (int)(e.ProgressPercentage ?? 0))));
		upgrader.DownloadCompleted += (_, _) => form1?.Invoke(() => form1.upgradeLbl.Visible = form1.upgradePb.Visible = false);

		checkForUpgradeBtn.Enabled = false;
		includePreReleaseCbox.Enabled = false;
		NuGetVersion? latestVersion = null;
		var result = await upgrader.CheckForUpgradeAsync(OnUpgradeAvailable, includePreReleaseCbox.Checked);

		checkForUpgradeBtn.Enabled = true;
		includePreReleaseCbox.Enabled = true;
		checkForUpgradeBtn.Text = result.Outcome switch
		{
			AppScaffolding.VersionCheckOutcome.UpToDate => "Libation is up to date. Check Again.",
			AppScaffolding.VersionCheckOutcome.UnableToDetermine => "Unable to check for updates. Try again later.",
			AppScaffolding.VersionCheckOutcome.UpdateAvailable when result.UpgradeProperties is { } p => $"Version {p.LatestRelease:3} is available",
			_ => "Check for Upgrade"
		};

		if (result.Outcome == AppScaffolding.VersionCheckOutcome.UpToDate && result.LatestPreReleaseVersion is { } preRelease)
		{
			MessageBox.Show(
				this,
				$"Libation is up to date.\n\nA newer pre-release (v{preRelease}) is available. Check \"Include pre-releases\" and check again to see it.",
				"Pre-release Available",
				MessageBoxButtons.OK,
				MessageBoxIcon.Information);
		}

		Task OnUpgradeAvailable(UpgradeEventArgs e)
		{
			var notificationResult = new UpgradeNotificationDialog(e.UpgradeProperties, e.CapUpgrade, e.UpgradeUnavailableSummary).ShowDialog(this);

			e.Ignore = notificationResult == DialogResult.Ignore;
			e.InstallUpgrade = notificationResult == DialogResult.Yes;
			latestVersion = e.UpgradeProperties.LatestRelease;

			return Task.CompletedTask;
		}
	}

	private void getLibationLbl_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
		=> Dinah.Core.Go.To.Url(AppScaffolding.LibationScaffolding.WebsiteUrl);

	private void donateLbl_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
		=> Dinah.Core.Go.To.Url(AppScaffolding.LibationScaffolding.DonateUrl);
}
