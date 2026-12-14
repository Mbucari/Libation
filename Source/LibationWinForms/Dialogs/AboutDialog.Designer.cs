namespace LibationWinForms.Dialogs
{
	partial class AboutDialog
	{
		/// <summary>
		/// Required designer variable.
		/// </summary>
		private System.ComponentModel.IContainer components = null;

		/// <summary>
		/// Clean up any resources being used.
		/// </summary>
		/// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
		protected override void Dispose(bool disposing)
		{
			if (disposing && (components != null))
			{
				components.Dispose();
			}
			base.Dispose(disposing);
		}

		#region Windows Form Designer generated code

		/// <summary>
		/// Required method for Designer support - do not modify
		/// the contents of this method with the code editor.
		/// </summary>
		private void InitializeComponent()
		{
			pictureBox1 = new System.Windows.Forms.PictureBox();
			releaseNotesLbl = new System.Windows.Forms.LinkLabel();
			checkForUpgradeBtn = new System.Windows.Forms.Button();
			includePreReleaseCbox = new System.Windows.Forms.CheckBox();
			getLibationLbl = new System.Windows.Forms.LinkLabel();
			donateLbl = new System.Windows.Forms.LinkLabel();
			groupBox1 = new System.Windows.Forms.GroupBox();
			additionalPeopleFlow = new System.Windows.Forms.FlowLayoutPanel();
			label1 = new System.Windows.Forms.Label();
			((System.ComponentModel.ISupportInitialize)pictureBox1).BeginInit();
			groupBox1.SuspendLayout();
			SuspendLayout();
			// 
			// pictureBox1
			// 
			pictureBox1.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
			pictureBox1.Image = Properties.Resources.cheers;
			pictureBox1.Location = new System.Drawing.Point(15, 114);
			pictureBox1.Margin = new System.Windows.Forms.Padding(4);
			pictureBox1.Name = "pictureBox1";
			pictureBox1.Size = new System.Drawing.Size(512, 262);
			pictureBox1.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
			pictureBox1.TabIndex = 0;
			pictureBox1.TabStop = false;
			// 
			// releaseNotesLbl
			// 
			releaseNotesLbl.AutoSize = true;
			releaseNotesLbl.Font = new System.Drawing.Font("Segoe UI", 11F);
			releaseNotesLbl.Location = new System.Drawing.Point(15, 15);
			releaseNotesLbl.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			releaseNotesLbl.Name = "releaseNotesLbl";
			releaseNotesLbl.Size = new System.Drawing.Size(218, 25);
			releaseNotesLbl.TabIndex = 2;
			releaseNotesLbl.TabStop = true;
			releaseNotesLbl.Text = "Libation Classic v11.0.0.0";
			releaseNotesLbl.LinkClicked += releaseNotesLbl_LinkClicked;
			// 
			// checkForUpgradeBtn
			// 
			checkForUpgradeBtn.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
			checkForUpgradeBtn.Font = new System.Drawing.Font("Segoe UI", 10F);
			checkForUpgradeBtn.Location = new System.Drawing.Point(15, 68);
			checkForUpgradeBtn.Margin = new System.Windows.Forms.Padding(4);
			checkForUpgradeBtn.Name = "checkForUpgradeBtn";
			checkForUpgradeBtn.Size = new System.Drawing.Size(512, 39);
			checkForUpgradeBtn.TabIndex = 3;
			checkForUpgradeBtn.Text = "Check for Upgrade";
			checkForUpgradeBtn.UseVisualStyleBackColor = true;
			checkForUpgradeBtn.Click += checkForUpgradeBtn_Click;
			// 
			// includePreReleaseCbox
			// 
			includePreReleaseCbox.AutoSize = true;
			includePreReleaseCbox.Location = new System.Drawing.Point(12, 91);
			includePreReleaseCbox.Name = "includePreReleaseCbox";
			includePreReleaseCbox.Size = new System.Drawing.Size(134, 19);
			includePreReleaseCbox.TabIndex = 11;
			includePreReleaseCbox.Text = "Include pre-releases";
			includePreReleaseCbox.UseVisualStyleBackColor = true;
			// 
			// getLibationLbl
			// 
			getLibationLbl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
			getLibationLbl.AutoSize = true;
			getLibationLbl.Font = new System.Drawing.Font("Segoe UI", 11F);
			getLibationLbl.Location = new System.Drawing.Point(306, 15);
			getLibationLbl.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			getLibationLbl.Name = "getLibationLbl";
			getLibationLbl.Size = new System.Drawing.Size(203, 25);
			getLibationLbl.TabIndex = 7;
			getLibationLbl.TabStop = true;
			getLibationLbl.Text = "https://getlibation.com";
			getLibationLbl.LinkClicked += getLibationLbl_LinkClicked;
			// 
			// donateLbl
			// 
			donateLbl.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
			donateLbl.AutoSize = true;
			donateLbl.Font = new System.Drawing.Font("Segoe UI", 11F);
			donateLbl.Location = new System.Drawing.Point(231, 15);
			donateLbl.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			donateLbl.Name = "donateLbl";
			donateLbl.Size = new System.Drawing.Size(73, 25);
			donateLbl.TabIndex = 8;
			donateLbl.TabStop = true;
			donateLbl.Text = "Donate";
			donateLbl.LinkClicked += donateLbl_LinkClicked;
			// 
			// groupBox1
			// 
			groupBox1.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
			groupBox1.Controls.Add(additionalPeopleFlow);
			groupBox1.Location = new System.Drawing.Point(15, 384);
			groupBox1.Margin = new System.Windows.Forms.Padding(4);
			groupBox1.Name = "groupBox1";
			groupBox1.Padding = new System.Windows.Forms.Padding(4);
			groupBox1.Size = new System.Drawing.Size(512, 205);
			groupBox1.TabIndex = 10;
			groupBox1.TabStop = false;
			groupBox1.Text = "Acknowledgements";
			// 
			// additionalPeopleFlow
			// 
			additionalPeopleFlow.AutoScroll = true;
			additionalPeopleFlow.Dock = System.Windows.Forms.DockStyle.Fill;
			additionalPeopleFlow.Location = new System.Drawing.Point(4, 24);
			additionalPeopleFlow.Margin = new System.Windows.Forms.Padding(0);
			additionalPeopleFlow.Name = "additionalPeopleFlow";
			additionalPeopleFlow.Size = new System.Drawing.Size(504, 177);
			additionalPeopleFlow.TabIndex = 10;
			// 
			// label1
			// 
			label1.AutoSize = true;
			label1.Location = new System.Drawing.Point(109, 44);
			label1.Margin = new System.Windows.Forms.Padding(4, 0, 4, 0);
			label1.Name = "label1";
			label1.Size = new System.Drawing.Size(195, 20);
			label1.TabIndex = 11;
			label1.Text = "Additional Contributions by:";
			// 
			// AboutDialog
			// 
			AutoScaleDimensions = new System.Drawing.SizeF(120F, 120F);
			AutoScaleMode = System.Windows.Forms.AutoScaleMode.Dpi;
			ClientSize = new System.Drawing.Size(542, 604);
			Controls.Add(label1);
			Controls.Add(groupBox1);
			Controls.Add(donateLbl);
			Controls.Add(getLibationLbl);
			Controls.Add(checkForUpgradeBtn);
			Controls.Add(includePreReleaseCbox);
			Controls.Add(releaseNotesLbl);
			Controls.Add(pictureBox1);
			Margin = new System.Windows.Forms.Padding(4);
			MinimumSize = new System.Drawing.Size(552, 651);
			Name = "AboutDialog";
			StartPosition = System.Windows.Forms.FormStartPosition.CenterParent;
			Text = "About Libation";
			((System.ComponentModel.ISupportInitialize)pictureBox1).EndInit();
			groupBox1.ResumeLayout(false);
			ResumeLayout(false);
			PerformLayout();
		}

		#endregion

		private System.Windows.Forms.PictureBox pictureBox1;
		private System.Windows.Forms.LinkLabel releaseNotesLbl;
		private System.Windows.Forms.Button checkForUpgradeBtn;
		private System.Windows.Forms.CheckBox includePreReleaseCbox;
		private System.Windows.Forms.LinkLabel getLibationLbl;
		private System.Windows.Forms.LinkLabel donateLbl;
		private System.Windows.Forms.GroupBox groupBox1;
		private System.Windows.Forms.FlowLayoutPanel additionalPeopleFlow;
		private System.Windows.Forms.Label label1;
	}
}