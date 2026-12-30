using AetherPilot.Controls;

namespace AetherPilot
{
    partial class AboutForm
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
            LabelTitle = new Label();
            LabelDescription = new Label();
            LinkLabelSource = new LinkLabel();
            LinkLabelIssues = new LinkLabel();
            SuspendLayout();
            // 
            // LabelTitle
            // 
            LabelTitle.BackColor = Color.Transparent;
            LabelTitle.Font = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point, 0);
            LabelTitle.ForeColor = Theme.TextPrimary;
            LabelTitle.Location = new Point(12, 9);
            LabelTitle.Name = "LabelTitle";
            LabelTitle.Size = new Size(400, 36);
            LabelTitle.TabIndex = 0;
            LabelTitle.Text = "AetherPilot\r\nv";
            LabelTitle.TextAlign = ContentAlignment.TopCenter;
            // 
            // LabelDescription
            // 
            LabelDescription.BackColor = Color.Transparent;
            LabelDescription.ForeColor = Theme.TextSecondary;
            LabelDescription.Location = new Point(12, 55);
            LabelDescription.Name = "LabelDescription";
            LabelDescription.Size = new Size(400, 20);
            LabelDescription.TabIndex = 1;
            LabelDescription.Text = "This program is free and open source";
            LabelDescription.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // LinkLabelSource
            // 
            LinkLabelSource.LinkArea = new LinkArea(8, 46);
            LinkLabelSource.BackColor = Color.Transparent;
            LinkLabelSource.LinkColor = Color.FromArgb(20, 130, 88);
            LinkLabelSource.ActiveLinkColor = Theme.Ink;
            LinkLabelSource.VisitedLinkColor = Color.FromArgb(20, 130, 88);
            LinkLabelSource.Location = new Point(12, 80);
            LinkLabelSource.Name = "LinkLabelSource";
            LinkLabelSource.Size = new Size(400, 20);
            LinkLabelSource.TabIndex = 2;
            LinkLabelSource.TabStop = true;
            LinkLabelSource.Text = "Source: https://github.com/Gliertudou/AetherPilot";
            LinkLabelSource.TextAlign = ContentAlignment.MiddleCenter;
            LinkLabelSource.UseCompatibleTextRendering = true;
            LinkLabelSource.LinkClicked += LinkLabelSource_LinkClicked;
            // 
            // LinkLabelIssues
            // 
            LinkLabelIssues.LinkArea = new LinkArea(84, 53);
            LinkLabelIssues.BackColor = Color.Transparent;
            LinkLabelIssues.ForeColor = Theme.TextSecondary;
            LinkLabelIssues.LinkColor = Color.FromArgb(20, 130, 88);
            LinkLabelIssues.ActiveLinkColor = Theme.Ink;
            LinkLabelIssues.VisitedLinkColor = Color.FromArgb(20, 130, 88);
            LinkLabelIssues.Location = new Point(12, 102);
            LinkLabelIssues.Name = "LinkLabelIssues";
            LinkLabelIssues.Size = new Size(400, 80);
            LinkLabelIssues.TabIndex = 3;
            LinkLabelIssues.TabStop = true;
            LinkLabelIssues.Text = "If you encounter any problems or have a suggestion\r\nGo ahead and submit an issue at\r\n\r\nhttps://github.com/Gliertudou/AetherPilot/issues";
            LinkLabelIssues.TextAlign = ContentAlignment.TopCenter;
            LinkLabelIssues.UseCompatibleTextRendering = true;
            LinkLabelIssues.LinkClicked += LinkLabelIssues_LinkClicked;
            // 
            // AboutForm
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Theme.WindowBack;
            ClientSize = new Size(424, 196);
            Controls.Add(LinkLabelIssues);
            Controls.Add(LinkLabelSource);
            Controls.Add(LabelDescription);
            Controls.Add(LabelTitle);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "AboutForm";
            StartPosition = FormStartPosition.CenterParent;
            Text = "About";
            Load += AboutForm_Load;
            ResumeLayout(false);
        }

        #endregion

        private Label LabelTitle;
        private Label LabelDescription;
        private LinkLabel LinkLabelSource;
        private LinkLabel LinkLabelIssues;
    }
}