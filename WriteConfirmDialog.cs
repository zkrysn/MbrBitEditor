using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace MbrBitEditor
{
    public sealed class WriteConfirmDialog : Form
    {
        private readonly CheckBox _chkLockVolumes;
        private readonly CheckBox _chkUnderstand;
        private readonly TextBox _txtConfirmWord;
        private readonly Button _btnCommit;

        public bool LockNonSystemVolumes
        {
            get { return _chkLockVolumes.Enabled && _chkLockVolumes.Checked; }
        }

        public WriteConfirmDialog(PhysicalDriveInfo drive, MbrDocument document, List<ByteDiff> diffs, string plannedBackupPath)
        {
            Text = "Fiziksel Diske MBR Yazma Onayı";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(720, 560);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);

            // Warning Header Banner
            Panel banner = new Panel();
            banner.Dock = DockStyle.Top;
            banner.Height = 68;
            banner.BackColor = Color.FromArgb(165, 28, 24);
            banner.Padding = new Padding(14, 10, 14, 10);

            Label lblTitle = new Label();
            lblTitle.Text = "DİKKAT: Fiziksel diskin 0. sektörüne (MBR) doğrudan yazmak üzeresiniz!";
            lblTitle.ForeColor = Color.White;
            lblTitle.Font = new Font("Segoe UI", 11f, FontStyle.Bold);
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(14, 10);
            banner.Controls.Add(lblTitle);

            Label lblSub = new Label();
            lblSub.Text = string.Format("Hedef: {0} — {1} ({2})", drive.DevicePath, drive.Model, drive.FormattedSize);
            lblSub.ForeColor = Color.FromArgb(255, 228, 220);
            lblSub.Font = new Font("Segoe UI", 9.2f, FontStyle.Regular);
            lblSub.AutoSize = true;
            lblSub.Location = new Point(14, 38);
            banner.Controls.Add(lblSub);
            Controls.Add(banner);

            // Contextual Warnings Box
            string warningsText = BuildWarningsText(drive, document, diffs);
            TextBox txtWarnings = new TextBox();
            txtWarnings.Multiline = true;
            txtWarnings.ReadOnly = true;
            txtWarnings.ScrollBars = ScrollBars.Vertical;
            txtWarnings.BackColor = Color.FromArgb(255, 248, 232);
            txtWarnings.ForeColor = Color.FromArgb(120, 45, 0);
            txtWarnings.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            txtWarnings.Location = new Point(14, 78);
            txtWarnings.Size = new Size(692, 82);
            txtWarnings.Text = warningsText;
            Controls.Add(txtWarnings);

            // Diff summary label
            int totalFlippedBits = 0;
            for (int i = 0; i < diffs.Count; i++) totalFlippedBits += diffs[i].FlippedBitCount;

            Label lblDiffHeader = new Label();
            lblDiffHeader.Text = string.Format("Değiştirilen Baytlar ({0} bayt, toplam {1} bit değişikliği):", diffs.Count, totalFlippedBits);
            lblDiffHeader.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblDiffHeader.AutoSize = true;
            lblDiffHeader.Location = new Point(14, 168);
            Controls.Add(lblDiffHeader);

            // Diff ListView
            ListView lvDiffs = new ListView();
            lvDiffs.View = View.Details;
            lvDiffs.FullRowSelect = true;
            lvDiffs.GridLines = true;
            lvDiffs.Font = new Font("Consolas", 8.8f, FontStyle.Regular);
            lvDiffs.Location = new Point(14, 190);
            lvDiffs.Size = new Size(692, 182);
            lvDiffs.Columns.Add("Ofset", 64);
            lvDiffs.Columns.Add("Eski (Hex / İkili)", 135);
            lvDiffs.Columns.Add("Yeni (Hex / İkili)", 135);
            lvDiffs.Columns.Add("Değişen Bitler", 150);
            lvDiffs.Columns.Add("MBR Alanı", 190);

            for (int i = 0; i < diffs.Count; i++)
            {
                ByteDiff d = diffs[i];
                ListViewItem item = new ListViewItem(string.Format("0x{0:X3}", d.Offset));
                item.SubItems.Add(string.Format("0x{0:X2}  {1}", d.OriginalValue, MbrDocument.ToBinaryString(d.OriginalValue)));
                item.SubItems.Add(string.Format("0x{0:X2}  {1}", d.CurrentValue, MbrDocument.ToBinaryString(d.CurrentValue)));
                item.SubItems.Add(d.FlippedBitsText);
                item.SubItems.Add(d.FieldDescription);
                lvDiffs.Items.Add(item);
            }
            Controls.Add(lvDiffs);

            // Automatic backup info
            Label lblBackup = new Label();
            lblBackup.Text = "Otomatik Yedek: Yazma öncesi mevcut MBR şu dosyaya kaydedilecek:\r\n" + plannedBackupPath;
            lblBackup.ForeColor = Color.FromArgb(20, 95, 50);
            lblBackup.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            lblBackup.Location = new Point(14, 380);
            lblBackup.Size = new Size(692, 34);
            Controls.Add(lblBackup);

            // Lock volumes option (non-system drives only)
            _chkLockVolumes = new CheckBox();
            _chkLockVolumes.Location = new Point(14, 420);
            _chkLockVolumes.Size = new Size(692, 22);
            if (drive.IsSystemDrive)
            {
                _chkLockVolumes.Text = "Birim kilitleme/ayırma (Sistem diskinde devre dışı — sektör 0 doğrudan yazılır)";
                _chkLockVolumes.Enabled = false;
                _chkLockVolumes.Checked = false;
            }
            else
            {
                _chkLockVolumes.Text = "Yazma sırasında bu harici/ikincil diskteki birimleri kilitle ve ayır (USB/raw erişim için önerilir)";
                _chkLockVolumes.Enabled = true;
                _chkLockVolumes.Checked = drive.IsRemovable;
            }
            Controls.Add(_chkLockVolumes);

            // Confirmation checkbox
            _chkUnderstand = new CheckBox();
            _chkUnderstand.Text = "Riskleri anladım; hatalı MBR bitlerinin işletim sisteminin açılmasını veya bölümlere erişimi bozabileceğini biliyorum.";
            _chkUnderstand.Font = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            _chkUnderstand.Location = new Point(14, 448);
            _chkUnderstand.Size = new Size(692, 24);
            _chkUnderstand.CheckedChanged += OnConfirmInputChanged;
            Controls.Add(_chkUnderstand);

            // Type "YAZ" confirmation
            Label lblType = new Label();
            lblType.Text = "Onaylamak için büyük harfle  YAZ  yazın:";
            lblType.AutoSize = true;
            lblType.Location = new Point(14, 484);
            Controls.Add(lblType);

            _txtConfirmWord = new TextBox();
            _txtConfirmWord.Location = new Point(242, 481);
            _txtConfirmWord.Size = new Size(110, 24);
            _txtConfirmWord.Font = new Font("Consolas", 10f, FontStyle.Bold);
            _txtConfirmWord.TextChanged += OnConfirmInputChanged;
            Controls.Add(_txtConfirmWord);

            // Buttons
            Button btnCancel = new Button();
            btnCancel.Text = "İptal";
            btnCancel.DialogResult = DialogResult.Cancel;
            btnCancel.Location = new Point(512, 514);
            btnCancel.Size = new Size(92, 32);
            Controls.Add(btnCancel);

            _btnCommit = new Button();
            _btnCommit.Text = "Diske Yaz";
            _btnCommit.DialogResult = DialogResult.OK;
            _btnCommit.Enabled = false;
            _btnCommit.BackColor = Color.FromArgb(190, 35, 30);
            _btnCommit.ForeColor = Color.White;
            _btnCommit.FlatStyle = FlatStyle.Flat;
            _btnCommit.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnCommit.Location = new Point(612, 514);
            _btnCommit.Size = new Size(94, 32);
            Controls.Add(_btnCommit);

            CancelButton = btnCancel;
        }

        private void OnConfirmInputChanged(object sender, EventArgs e)
        {
            bool wordOk = string.Equals(_txtConfirmWord.Text.Trim(), "YAZ", StringComparison.Ordinal);
            _btnCommit.Enabled = _chkUnderstand.Checked && wordOk;
        }

        private static string BuildWarningsText(PhysicalDriveInfo drive, MbrDocument document, List<ByteDiff> diffs)
        {
            StringBuilder sb = new StringBuilder();
            if (drive.IsSystemDrive)
            {
                sb.AppendLine("• [KRİTİK] Seçili disk çalışan Windows işletim sisteminin SİSTEM DİSKİDİR! Hatalı değişiklik sistemin yeniden açılmasını engelleyebilir.");
            }
            if (!document.HasValidBootSignature)
            {
                sb.AppendLine(string.Format("• [UYARI] Önyükleme imzası (0x1FE-0x1FF) standart 0x55AA değil (şu an: 0x{0:X2}{1:X2}). BIOS bu diski önyüklenebilir görmeyecektir!",
                    document.GetByte(0x1FE), document.GetByte(0x1FF)));
            }
            if (document.IsGptProtectiveMbr)
            {
                sb.AppendLine("• [UYARI] Bu diskte GPT Koruyucu MBR (Tip 0xEE) tespit edildi. Bölüm tablosunu değiştirmek GPT disk yapısını bozabilir.");
            }

            bool partTableTouched = false;
            for (int i = 0; i < diffs.Count; i++)
            {
                if (diffs[i].Offset >= 0x1BE && diffs[i].Offset <= 0x1FD)
                {
                    partTableTouched = true;
                    break;
                }
            }
            if (partTableTouched)
            {
                sb.AppendLine("• [UYARI] Bölüm Tablosu (0x1BE-0x1FD) üzerinde değişiklik yapıldı. Yanlış LBA/tip değerleri disk bölümlerini görünmez yapabilir.");
            }

            if (sb.Length == 0)
            {
                sb.AppendLine("• Yalnızca Bootstrap/Disk İmzası bölgesinde değişiklik görünüyor; yine de yazmadan önce otomatik yedek alınacaktır.");
            }
            return sb.ToString().TrimEnd();
        }
    }
}
