using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace MbrBitEditor
{
    public sealed class MainForm : Form
    {
        private readonly MbrDocument _doc = new MbrDocument();
        private List<PhysicalDriveInfo> _drives = new List<PhysicalDriveInfo>();
        private PhysicalDriveInfo _loadedDrive;
        private string _loadedFilePath;
        private bool _updatingEditorControls;

        // Top toolbar controls
        private ComboBox _cmbDrives;
        private Button _btnRefreshDrives;
        private Button _btnReadDrive;
        private Button _btnOpenFile;
        private Button _btnSaveBackup;
        private Button _btnRestoreOverlay;
        private Button _btnRevertAll;
        private Button _btnWriteDrive;

        // Left hex area
        private HexGridControl _hexGrid;

        // Right bit editor controls
        private Label _lblSelOffset;
        private Label _lblSelRegion;
        private Label _lblSelField;
        private Label _lblSelOrigCompare;
        private readonly Button[] _bitButtons = new Button[8];
        private TextBox _txtHex;
        private TextBox _txtBin;
        private TextBox _txtDec;
        private Label _lblSignedAscii;
        private Button _btnBitNot;
        private Button _btnBitShl;
        private Button _btnBitShr;
        private Button _btnByteZero;
        private Button _btnByteFF;
        private Button _btnByteRevert;

        // Right MBR structure inspector
        private Label _lblDiskSigVal;
        private Label _lblBootSigVal;
        private Label _lblGptStatus;
        private ListView _lvPartitions;

        // Status bar
        private ToolStripStatusLabel _stsSource;
        private ToolStripStatusLabel _stsChanges;
        private ToolStripStatusLabel _stsAdmin;

        public MainForm()
        {
            Text = "MBR Bit Düzenleyici — Fiziksel Disk Sektör 0 (Windows 7+ Uyumlu)";
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1020, 680);
            Size = new Size(1220, 770);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular);
            BackColor = Color.FromArgb(240, 243, 248);

            BuildLayout();
            RefreshDriveList();
            UpdateUiState();
        }

        private void BuildLayout()
        {
            // 1. Optional non-admin warning bar (docked at very top edge later)
            Panel adminBar = null;
            if (!NativeDisk.IsRunningAsAdministrator())
            {
                adminBar = new Panel();
                adminBar.Dock = DockStyle.Top;
                adminBar.Height = 36;
                adminBar.BackColor = Color.FromArgb(255, 240, 200);
                adminBar.Padding = new Padding(10, 5, 10, 5);

                Label lblWarn = new Label();
                lblWarn.Text = "Uyarı: Yönetici (Administrator) yetkisi olmadan fiziksel disklere (\\\\.\\PhysicalDriveN) erişilemez.";
                lblWarn.ForeColor = Color.FromArgb(140, 60, 0);
                lblWarn.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                lblWarn.AutoSize = true;
                lblWarn.Location = new Point(10, 9);
                adminBar.Controls.Add(lblWarn);

                Button btnElevate = new Button();
                btnElevate.Text = "Yönetici Olarak Yeniden Başlat";
                btnElevate.AutoSize = true;
                btnElevate.Location = new Point(620, 5);
                btnElevate.Click += OnRestartAsAdminClick;
                adminBar.Controls.Add(btnElevate);
            }

            // 2. Top Toolbar Panel (2 clean rows)
            Panel topPanel = new Panel();
            topPanel.Dock = DockStyle.Top;
            topPanel.Height = 82;
            topPanel.BackColor = Color.FromArgb(248, 250, 253);
            topPanel.Padding = new Padding(10, 8, 10, 6);

            // Row 1: Drive picker + Read
            Label lblDrive = new Label();
            lblDrive.Text = "Fiziksel Disk:";
            lblDrive.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            lblDrive.AutoSize = true;
            lblDrive.Location = new Point(10, 12);
            topPanel.Controls.Add(lblDrive);

            _cmbDrives = new ComboBox();
            _cmbDrives.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbDrives.Location = new Point(98, 9);
            _cmbDrives.Size = new Size(560, 24);
            _cmbDrives.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            topPanel.Controls.Add(_cmbDrives);

            _btnRefreshDrives = new Button();
            _btnRefreshDrives.Text = "Diskleri Yenile";
            _btnRefreshDrives.Location = new Point(666, 8);
            _btnRefreshDrives.Size = new Size(102, 26);
            _btnRefreshDrives.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRefreshDrives.Click += OnRefreshDrivesClick;
            topPanel.Controls.Add(_btnRefreshDrives);

            _btnReadDrive = new Button();
            _btnReadDrive.Text = "MBR Oku";
            _btnReadDrive.BackColor = Color.FromArgb(28, 102, 210);
            _btnReadDrive.ForeColor = Color.White;
            _btnReadDrive.FlatStyle = FlatStyle.Flat;
            _btnReadDrive.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnReadDrive.Location = new Point(774, 8);
            _btnReadDrive.Size = new Size(110, 26);
            _btnReadDrive.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnReadDrive.Click += OnReadDriveClick;
            topPanel.Controls.Add(_btnReadDrive);

            // Row 2: Backup, File, Revert, Write
            _btnOpenFile = new Button();
            _btnOpenFile.Text = "Dosyadan Aç (.bin)";
            _btnOpenFile.Location = new Point(10, 44);
            _btnOpenFile.Size = new Size(132, 28);
            _btnOpenFile.Click += OnOpenFileClick;
            topPanel.Controls.Add(_btnOpenFile);

            _btnSaveBackup = new Button();
            _btnSaveBackup.Text = "Yedek Kaydet (.bin)";
            _btnSaveBackup.Location = new Point(148, 44);
            _btnSaveBackup.Size = new Size(138, 28);
            _btnSaveBackup.Click += OnSaveBackupClick;
            topPanel.Controls.Add(_btnSaveBackup);

            _btnRestoreOverlay = new Button();
            _btnRestoreOverlay.Text = "Yedeği Üzerine Yükle (.bin)";
            _btnRestoreOverlay.Location = new Point(292, 44);
            _btnRestoreOverlay.Size = new Size(176, 28);
            _btnRestoreOverlay.Click += OnRestoreOverlayClick;
            topPanel.Controls.Add(_btnRestoreOverlay);

            _btnRevertAll = new Button();
            _btnRevertAll.Text = "Tüm Değişiklikleri Geri Al";
            _btnRevertAll.Location = new Point(474, 44);
            _btnRevertAll.Size = new Size(166, 28);
            _btnRevertAll.Click += OnRevertAllClick;
            topPanel.Controls.Add(_btnRevertAll);

            _btnWriteDrive = new Button();
            _btnWriteDrive.Text = "Diske Yaz (Sektör 0)...";
            _btnWriteDrive.BackColor = Color.FromArgb(190, 38, 32);
            _btnWriteDrive.ForeColor = Color.White;
            _btnWriteDrive.FlatStyle = FlatStyle.Flat;
            _btnWriteDrive.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _btnWriteDrive.Location = new Point(724, 44);
            _btnWriteDrive.Size = new Size(160, 28);
            _btnWriteDrive.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnWriteDrive.Click += OnWriteDriveClick;
            topPanel.Controls.Add(_btnWriteDrive);

            // Resize anchor alignment helper
            topPanel.Resize += delegate
            {
                int rightMargin = topPanel.ClientSize.Width - 10;
                _btnReadDrive.Left = rightMargin - _btnReadDrive.Width;
                _btnRefreshDrives.Left = _btnReadDrive.Left - _btnRefreshDrives.Width - 6;
                _cmbDrives.Width = Math.Max(200, _btnRefreshDrives.Left - _cmbDrives.Left - 8);
                _btnWriteDrive.Left = rightMargin - _btnWriteDrive.Width;
            };

            // 3. StatusStrip
            StatusStrip statusStrip = new StatusStrip();
            _stsSource = new ToolStripStatusLabel("Hazır — Disk veya .bin dosyası seçin");
            _stsSource.Spring = true;
            _stsSource.TextAlign = ContentAlignment.MiddleLeft;

            _stsChanges = new ToolStripStatusLabel("Değişiklik yok");
            _stsChanges.BorderSides = ToolStripStatusLabelBorderSides.Left;

            _stsAdmin = new ToolStripStatusLabel(NativeDisk.IsRunningAsAdministrator() ? "Yönetici: EVET" : "Yönetici: HAYIR");
            _stsAdmin.BorderSides = ToolStripStatusLabelBorderSides.Left;
            _stsAdmin.ForeColor = NativeDisk.IsRunningAsAdministrator() ? Color.DarkGreen : Color.DarkRed;

            statusStrip.Items.AddRange(new ToolStripItem[] { _stsSource, _stsChanges, _stsAdmin });

            // 4. Right Panel (Bit Editor + MBR Inspector)
            Panel rightPanel = new Panel();
            rightPanel.Dock = DockStyle.Right;
            rightPanel.Width = 445;
            rightPanel.Padding = new Padding(6, 8, 10, 8);
            rightPanel.AutoScroll = true;

            BuildRightPanel(rightPanel);

            // 5. Left/Fill Panel (Quick Jumps + Hex Grid + Color Legend)
            Panel leftPanel = new Panel();
            leftPanel.Dock = DockStyle.Fill;
            leftPanel.Padding = new Padding(10, 8, 6, 8);

            // Quick-jump bar
            FlowLayoutPanel jumpBar = new FlowLayoutPanel();
            jumpBar.Dock = DockStyle.Top;
            jumpBar.Height = 32;
            jumpBar.WrapContents = false;
            jumpBar.Padding = new Padding(0, 2, 0, 2);

            Label lblJump = new Label();
            lblJump.Text = "Hızlı Git:";
            lblJump.AutoSize = true;
            lblJump.Margin = new Padding(0, 6, 4, 0);
            lblJump.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            jumpBar.Controls.Add(lblJump);

            AddJumpButton(jumpBar, "Bootstrap (0x000)", 0x000);
            AddJumpButton(jumpBar, "Disk ID (0x1B8)", 0x1B8);
            AddJumpButton(jumpBar, "Bölüm 1 (0x1BE)", 0x1BE);
            AddJumpButton(jumpBar, "Bölüm 2 (0x1CE)", 0x1CE);
            AddJumpButton(jumpBar, "Bölüm 3 (0x1DE)", 0x1DE);
            AddJumpButton(jumpBar, "Bölüm 4 (0x1EE)", 0x1EE);
            AddJumpButton(jumpBar, "55 AA (0x1FE)", 0x1FE);

            // Legend bar at bottom of left panel
            FlowLayoutPanel legendBar = new FlowLayoutPanel();
            legendBar.Dock = DockStyle.Bottom;
            legendBar.Height = 28;
            legendBar.Padding = new Padding(0, 4, 0, 0);
            AddLegendSwatch(legendBar, "Bootstrap", HexGridControl.GetRegionBackColor(MbrRegion.BootstrapCode));
            AddLegendSwatch(legendBar, "Disk ID", HexGridControl.GetRegionBackColor(MbrRegion.DiskSignature));
            AddLegendSwatch(legendBar, "Bölüm 1", HexGridControl.GetRegionBackColor(MbrRegion.Partition1));
            AddLegendSwatch(legendBar, "Bölüm 2", HexGridControl.GetRegionBackColor(MbrRegion.Partition2));
            AddLegendSwatch(legendBar, "Bölüm 3", HexGridControl.GetRegionBackColor(MbrRegion.Partition3));
            AddLegendSwatch(legendBar, "Bölüm 4", HexGridControl.GetRegionBackColor(MbrRegion.Partition4));
            AddLegendSwatch(legendBar, "İmza 55AA", HexGridControl.GetRegionBackColor(MbrRegion.BootSignature));
            AddLegendSwatch(legendBar, "Değiştirildi", Color.FromArgb(255, 216, 198));

            _hexGrid = new HexGridControl();
            _hexGrid.Dock = DockStyle.Fill;
            _hexGrid.Document = _doc;
            _hexGrid.SelectedOffsetChanged += OnHexSelectionChanged;
            _hexGrid.ByteEdited += OnHexByteEdited;

            leftPanel.Controls.Add(_hexGrid);
            leftPanel.Controls.Add(jumpBar);
            leftPanel.Controls.Add(legendBar);

            // Add docked panels in WinForms reverse-layout order (Fill first -> docked last; outer bars last -> docked first)
            Controls.Add(leftPanel);
            Controls.Add(rightPanel);
            Controls.Add(topPanel);
            if (adminBar != null)
            {
                Controls.Add(adminBar);
            }
            Controls.Add(statusStrip);
        }

        private void BuildRightPanel(Panel container)
        {
            int y = 4;
            int w = 422;

            // Group 1: Selected Byte Manual Bit Editor
            GroupBox grpBit = new GroupBox();
            grpBit.Text = "Seçili Bayt — Manuel Bit Düzenleyici";
            grpBit.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            grpBit.Location = new Point(4, y);
            grpBit.Size = new Size(w, 330);
            container.Controls.Add(grpBit);

            Font normalFont = new Font("Segoe UI", 8.8f, FontStyle.Regular);
            Font boldFont = new Font("Segoe UI", 8.8f, FontStyle.Bold);
            Font monoFont = new Font("Consolas", 9.5f, FontStyle.Regular);

            _lblSelOffset = new Label();
            _lblSelOffset.Font = new Font("Consolas", 10f, FontStyle.Bold);
            _lblSelOffset.ForeColor = Color.FromArgb(24, 88, 185);
            _lblSelOffset.Location = new Point(12, 22);
            _lblSelOffset.Size = new Size(396, 20);
            _lblSelOffset.Text = "Ofset: -";
            grpBit.Controls.Add(_lblSelOffset);

            _lblSelRegion = new Label();
            _lblSelRegion.Font = boldFont;
            _lblSelRegion.ForeColor = Color.FromArgb(55, 65, 80);
            _lblSelRegion.Location = new Point(12, 44);
            _lblSelRegion.Size = new Size(396, 18);
            _lblSelRegion.Text = "Bölge: -";
            grpBit.Controls.Add(_lblSelRegion);

            _lblSelField = new Label();
            _lblSelField.Font = normalFont;
            _lblSelField.ForeColor = Color.FromArgb(75, 85, 100);
            _lblSelField.Location = new Point(12, 64);
            _lblSelField.Size = new Size(396, 20);
            _lblSelField.Text = "Alan: -";
            grpBit.Controls.Add(_lblSelField);

            // 8 Bit Toggle Buttons (Bit 7 MSB on left -> Bit 0 LSB on right)
            Label lblBitHint = new Label();
            lblBitHint.Text = "Tek tek bit değiştirmek için bit düğmelerine tıklayın (MSB b7 → LSB b0):";
            lblBitHint.Font = new Font("Segoe UI", 8.2f, FontStyle.Regular);
            lblBitHint.ForeColor = Color.DimGray;
            lblBitHint.Location = new Point(12, 88);
            lblBitHint.Size = new Size(396, 16);
            grpBit.Controls.Add(lblBitHint);

            int btnW = 46;
            int btnGap = 4;
            int startX = 12;
            int bitHeaderY = 108;
            int bitBtnY = 126;

            for (int pos = 0; pos < 8; pos++)
            {
                int bitIdx = 7 - pos; // 7 down to 0
                int weight = 1 << bitIdx;
                int bx = startX + (pos * (btnW + btnGap));

                Label lblBitMeta = new Label();
                lblBitMeta.Text = string.Format("b{0} ({1})", bitIdx, weight);
                lblBitMeta.Font = new Font("Consolas", 7.5f, FontStyle.Regular);
                lblBitMeta.ForeColor = Color.FromArgb(90, 100, 115);
                lblBitMeta.TextAlign = ContentAlignment.MiddleCenter;
                lblBitMeta.Location = new Point(bx, bitHeaderY);
                lblBitMeta.Size = new Size(btnW, 16);
                grpBit.Controls.Add(lblBitMeta);

                Button btnBit = new Button();
                btnBit.Tag = bitIdx;
                btnBit.Text = "0";
                btnBit.Font = new Font("Consolas", 14f, FontStyle.Bold);
                btnBit.FlatStyle = FlatStyle.Flat;
                btnBit.FlatAppearance.BorderSize = 2;
                btnBit.Location = new Point(bx, bitBtnY);
                btnBit.Size = new Size(btnW, 46);
                btnBit.Cursor = Cursors.Hand;
                btnBit.Click += OnBitButtonClick;
                grpBit.Controls.Add(btnBit);
                _bitButtons[bitIdx] = btnBit;
            }

            // Original vs Current comparison
            _lblSelOrigCompare = new Label();
            _lblSelOrigCompare.Font = new Font("Consolas", 8.5f, FontStyle.Regular);
            _lblSelOrigCompare.ForeColor = Color.FromArgb(70, 80, 95);
            _lblSelOrigCompare.Location = new Point(12, 178);
            _lblSelOrigCompare.Size = new Size(396, 18);
            _lblSelOrigCompare.Text = "Orijinal: -";
            grpBit.Controls.Add(_lblSelOrigCompare);

            // Direct Hex / Binary / Dec input row
            int inputY = 204;
            Label lblHex = new Label { Text = "Hex:", Font = normalFont, Location = new Point(12, inputY + 3), Size = new Size(34, 20) };
            _txtHex = new TextBox { Font = monoFont, Location = new Point(46, inputY), Size = new Size(52, 23), MaxLength = 2 };
            _txtHex.KeyDown += OnDirectValueKeyDown;
            _txtHex.Leave += OnHexBoxLeave;

            Label lblBin = new Label { Text = "İkili:", Font = normalFont, Location = new Point(108, inputY + 3), Size = new Size(32, 20) };
            _txtBin = new TextBox { Font = monoFont, Location = new Point(142, inputY), Size = new Size(92, 23), MaxLength = 8 };
            _txtBin.KeyDown += OnDirectValueKeyDown;
            _txtBin.Leave += OnBinBoxLeave;

            Label lblDec = new Label { Text = "Dec:", Font = normalFont, Location = new Point(244, inputY + 3), Size = new Size(34, 20) };
            _txtDec = new TextBox { Font = monoFont, Location = new Point(280, inputY), Size = new Size(52, 23), MaxLength = 3 };
            _txtDec.KeyDown += OnDirectValueKeyDown;
            _txtDec.Leave += OnDecBoxLeave;

            _lblSignedAscii = new Label { Font = new Font("Consolas", 8.5f, FontStyle.Regular), ForeColor = Color.DimGray, Location = new Point(338, inputY + 4), Size = new Size(76, 18), Text = "" };

            grpBit.Controls.AddRange(new Control[] { lblHex, _txtHex, lblBin, _txtBin, lblDec, _txtDec, _lblSignedAscii });

            // Quick bit operations row 1 & 2
            int opsY1 = 242;
            int opsY2 = 278;

            _btnBitNot = MakeOpButton("Tersle (NOT)", 12, opsY1, 128);
            _btnBitNot.Click += OnBitNotClick;
            _btnBitShl = MakeOpButton("<< Sola Kaydır", 146, opsY1, 128);
            _btnBitShl.Click += OnBitShlClick;
            _btnBitShr = MakeOpButton(">> Sağa Kaydır", 280, opsY1, 128);
            _btnBitShr.Click += OnBitShrClick;

            _btnByteZero = MakeOpButton("0x00 Yap", 12, opsY2, 128);
            _btnByteZero.Click += OnByteZeroClick;
            _btnByteFF = MakeOpButton("0xFF Yap", 146, opsY2, 128);
            _btnByteFF.Click += OnByteFFClick;
            _btnByteRevert = MakeOpButton("Baytı Geri Al (Ctrl+Z)", 280, opsY2, 128);
            _btnByteRevert.Click += OnByteRevertClick;

            grpBit.Controls.AddRange(new Control[] { _btnBitNot, _btnBitShl, _btnBitShr, _btnByteZero, _btnByteFF, _btnByteRevert });

            // Group 2: Live MBR Structure Inspector
            GroupBox grpMbr = new GroupBox();
            grpMbr.Text = "Canlı MBR Yapı Çözümleyici";
            grpMbr.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            grpMbr.Location = new Point(4, grpBit.Bottom + 10);
            grpMbr.Size = new Size(w, 272);
            container.Controls.Add(grpMbr);

            Label lblDs = new Label { Text = "Disk İmzası (0x1B8):", Font = normalFont, Location = new Point(12, 24), Size = new Size(134, 18) };
            _lblDiskSigVal = new Label { Text = "-", Font = new Font("Consolas", 9.5f, FontStyle.Bold), Location = new Point(150, 23), Size = new Size(256, 20) };

            Label lblBs = new Label { Text = "Önyükleme İmzası:", Font = normalFont, Location = new Point(12, 48), Size = new Size(134, 18) };
            _lblBootSigVal = new Label { Text = "-", Font = new Font("Consolas", 9.5f, FontStyle.Bold), Location = new Point(150, 47), Size = new Size(256, 20) };

            _lblGptStatus = new Label { Text = "", Font = new Font("Segoe UI", 8.4f, FontStyle.Bold), ForeColor = Color.FromArgb(160, 75, 0), Location = new Point(12, 70), Size = new Size(396, 18) };

            Label lblPartHint = new Label { Text = "Bölüm Tablosu (0x1BE-0x1FD) — Satıra tıklayarak bayta gidin:", Font = new Font("Segoe UI", 8.2f, FontStyle.Regular), ForeColor = Color.DimGray, Location = new Point(12, 92), Size = new Size(396, 16) };

            _lvPartitions = new ListView();
            _lvPartitions.View = View.Details;
            _lvPartitions.FullRowSelect = true;
            _lvPartitions.GridLines = true;
            _lvPartitions.MultiSelect = false;
            _lvPartitions.Font = new Font("Consolas", 8.4f, FontStyle.Regular);
            _lvPartitions.Location = new Point(12, 112);
            _lvPartitions.Size = new Size(398, 146);
            _lvPartitions.Columns.Add("#", 24);
            _lvPartitions.Columns.Add("Durum", 52);
            _lvPartitions.Columns.Add("Tip", 118);
            _lvPartitions.Columns.Add("Başl. LBA", 72);
            _lvPartitions.Columns.Add("Sektör", 64);
            _lvPartitions.Columns.Add("Boyut", 62);
            _lvPartitions.SelectedIndexChanged += OnPartitionRowSelected;

            grpMbr.Controls.AddRange(new Control[] { lblDs, _lblDiskSigVal, lblBs, _lblBootSigVal, _lblGptStatus, lblPartHint, _lvPartitions });
        }

        private Button MakeOpButton(string text, int x, int y, int width)
        {
            Button b = new Button();
            b.Text = text;
            b.Font = new Font("Segoe UI", 8.4f, FontStyle.Regular);
            b.Location = new Point(x, y);
            b.Size = new Size(width, 28);
            return b;
        }

        private void AddJumpButton(FlowLayoutPanel bar, string text, int offset)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.Font = new Font("Segoe UI", 8f, FontStyle.Regular);
            btn.AutoSize = true;
            btn.Height = 24;
            btn.Margin = new Padding(2, 2, 2, 2);
            btn.Tag = offset;
            btn.Click += delegate
            {
                if (_doc.IsLoaded)
                {
                    _hexGrid.SelectedOffset = offset;
                    _hexGrid.Focus();
                }
            };
            bar.Controls.Add(btn);
        }

        private void AddLegendSwatch(FlowLayoutPanel bar, string label, Color color)
        {
            Panel swatch = new Panel();
            swatch.BackColor = color;
            swatch.BorderStyle = BorderStyle.FixedSingle;
            swatch.Size = new Size(12, 12);
            swatch.Margin = new Padding(6, 5, 2, 0);

            Label lbl = new Label();
            lbl.Text = label;
            lbl.Font = new Font("Segoe UI", 7.8f, FontStyle.Regular);
            lbl.AutoSize = true;
            lbl.Margin = new Padding(0, 4, 4, 0);

            bar.Controls.Add(swatch);
            bar.Controls.Add(lbl);
        }

        private void RefreshDriveList()
        {
            _cmbDrives.Items.Clear();
            try
            {
                _drives = NativeDisk.EnumeratePhysicalDrives();
                for (int i = 0; i < _drives.Count; i++)
                {
                    _cmbDrives.Items.Add(_drives[i]);
                }
                if (_cmbDrives.Items.Count > 0)
                {
                    _cmbDrives.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                _drives = new List<PhysicalDriveInfo>();
                MessageBox.Show(this, "Fiziksel diskler listelenirken hata oluştu:\r\n" + ex.Message,
                    "Disk Listeleme Uyarısı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnRestartAsAdminClick(object sender, EventArgs e)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                Application.Exit();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Yönetici yetkisiyle yeniden başlatılamadı:\r\n" + ex.Message,
                    "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnRefreshDrivesClick(object sender, EventArgs e)
        {
            RefreshDriveList();
            UpdateUiState();
        }

        private void OnReadDriveClick(object sender, EventArgs e)
        {
            PhysicalDriveInfo selected = _cmbDrives.SelectedItem as PhysicalDriveInfo;
            if (selected == null)
            {
                MessageBox.Show(this, "Lütfen önce bir fiziksel disk seçin.", "Disk Seçilmedi",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (_doc.IsLoaded && _doc.GetDiffs().Count > 0)
            {
                DialogResult dr = MessageBox.Show(this,
                    "Kaydedilmemiş değişiklikler var. Yeni diskin MBR verisini okumak mevcut değişiklikleri silecek. Devam edilsin mi?",
                    "Değişiklikler Kaybolacak", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (dr != DialogResult.Yes) return;
            }

            try
            {
                byte[] mbr = NativeDisk.ReadMbr(selected.DriveNumber, selected.BytesPerSector);
                _loadedDrive = selected;
                _loadedFilePath = null;
                _doc.Load(mbr, selected.DevicePath, true, selected.DriveNumber, selected.BytesPerSector);
                _hexGrid.Document = _doc;
                _hexGrid.SelectedOffset = 0x1BE; // Start at partition table or 0
                _hexGrid.SelectedOffset = 0x000;
                _hexGrid.Invalidate();
                UpdateUiState();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "MBR Okuma Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnOpenFileClick(object sender, EventArgs e)
        {
            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "MBR İmaj / Yedek Dosyası Aç (512 bayt)";
                ofd.Filter = "MBR / Disk İmaj Dosyaları (*.bin;*.img;*.mbr)|*.bin;*.img;*.mbr|Tüm Dosyalar (*.*)|*.*";
                if (ofd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    byte[] data = ReadFirst512Bytes(ofd.FileName);
                    _loadedDrive = null;
                    _loadedFilePath = ofd.FileName;
                    _doc.Load(data, Path.GetFileName(ofd.FileName), false, -1, 512);
                    _hexGrid.Document = _doc;
                    _hexGrid.SelectedOffset = 0;
                    _hexGrid.Invalidate();
                    UpdateUiState();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Dosya okunamadı:\r\n" + ex.Message, "Dosya Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnSaveBackupClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;

            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Mevcut 512 Bayt MBR Verisini Kaydet";
                sfd.Filter = "MBR Yedek Dosyası (*.bin)|*.bin|Disk İmajı (*.img)|*.img|Tüm Dosyalar (*.*)|*.*";
                sfd.FileName = _doc.IsPhysicalDrive
                    ? string.Format("MBR_PhysicalDrive{0}_{1}.bin", _doc.PhysicalDriveNumber, DateTime.Now.ToString("yyyyMMdd_HHmmss"))
                    : string.Format("MBR_edited_{0}.bin", DateTime.Now.ToString("yyyyMMdd_HHmmss"));

                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    File.WriteAllBytes(sfd.FileName, _doc.GetCurrentCopy());
                    if (!_doc.IsPhysicalDrive && string.Equals(sfd.FileName, _loadedFilePath, StringComparison.OrdinalIgnoreCase))
                    {
                        _doc.CommitCurrentAsOriginal();
                        _hexGrid.Invalidate();
                        UpdateUiState();
                    }
                    MessageBox.Show(this, "512 baytlık MBR verisi kaydedildi:\r\n" + sfd.FileName,
                        "Kaydedildi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Dosya kaydedilemedi:\r\n" + ex.Message, "Kayıt Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnRestoreOverlayClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;

            using (OpenFileDialog ofd = new OpenFileDialog())
            {
                ofd.Title = "Yedek MBR Dosyasını Düzenleyiciye Yükle (.bin)";
                ofd.Filter = "MBR Yedek Dosyaları (*.bin;*.img;*.mbr)|*.bin;*.img;*.mbr|Tüm Dosyalar (*.*)|*.*";
                if (ofd.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    byte[] data = ReadFirst512Bytes(ofd.FileName);
                    _doc.LoadOverlayIntoCurrent(data);
                    _hexGrid.Invalidate();
                    UpdateUiState();
                    MessageBox.Show(this,
                        "Yedek dosya düzenleyici belleğine yüklendi. Farkları inceledikten sonra 'Diske Yaz' ile diske uygulayabilirsiniz.",
                        "Yedek Yüklendi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Yedek dosyası okunamadı:\r\n" + ex.Message, "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnRevertAllClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;
            _doc.RevertAll();
            _hexGrid.Invalidate();
            UpdateUiState();
        }

        private void OnWriteDriveClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded || !_doc.IsPhysicalDrive || _loadedDrive == null)
            {
                MessageBox.Show(this, "Fiziksel diske yazmak için önce bir fiziksel diskin MBR verisini okuyun.",
                    "Fiziksel Disk Yüklü Değil", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            List<ByteDiff> diffs = _doc.GetDiffs();
            if (diffs.Count == 0)
            {
                MessageBox.Show(this, "Yazılacak herhangi bir bit/bayt değişikliği yok.",
                    "Değişiklik Yok", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string backupDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backups");
            string plannedBackup = NativeDisk.BuildBackupFilePath(_loadedDrive.DriveNumber, backupDir);

            using (WriteConfirmDialog dlg = new WriteConfirmDialog(_loadedDrive, _doc, diffs, plannedBackup))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                try
                {
                    WriteMbrResult result = NativeDisk.WriteMbr(
                        _loadedDrive.DriveNumber,
                        _loadedDrive.BytesPerSector,
                        _doc.GetCurrentCopy(),
                        dlg.LockNonSystemVolumes,
                        backupDir);

                    _doc.CommitCurrentAsOriginal();
                    _hexGrid.Invalidate();
                    UpdateUiState();

                    string verifyText = result.Verified
                        ? "Doğrulama BAŞARILI: Diskten geri okunan 512 bayt yazılan veriyle birebir eşleşiyor."
                        : "UYARI: Diskten geri okunan veri yazılan veriyle tam eşleşmedi! Lütfen 'MBR Oku' ile tekrar kontrol edin.";

                    MessageBox.Show(this,
                        string.Format("MBR ({0} bayt) fiziksel diske yazıldı.\r\n\r\n{1}\r\n\r\nOtomatik yedek dosyası:\r\n{2}",
                            result.BytesWritten, verifyText, result.BackupFilePath),
                        result.Verified ? "Yazma Başarılı" : "Doğrulama Uyarısı",
                        MessageBoxButtons.OK,
                        result.Verified ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Diske yazma başarısız oldu:\r\n\r\n" + ex.Message,
                        "Yazma Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void OnHexSelectionChanged(object sender, EventArgs e)
        {
            UpdateSelectedByteEditor();
        }

        private void OnHexByteEdited(object sender, EventArgs e)
        {
            UpdateUiState();
        }

        private void OnBitButtonClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;
            Button btn = sender as Button;
            if (btn == null || !(btn.Tag is int)) return;

            int bitIdx = (int)btn.Tag;
            _doc.ToggleBit(_hexGrid.SelectedOffset, bitIdx);
            _hexGrid.Invalidate();
            UpdateUiState();
        }

        private void OnDirectValueKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                if (sender == _txtHex) ApplyHexText();
                else if (sender == _txtBin) ApplyBinText();
                else if (sender == _txtDec) ApplyDecText();
            }
        }

        private void OnHexBoxLeave(object sender, EventArgs e)
        {
            ApplyHexText();
        }

        private void OnBinBoxLeave(object sender, EventArgs e)
        {
            ApplyBinText();
        }

        private void OnDecBoxLeave(object sender, EventArgs e)
        {
            ApplyDecText();
        }

        private void ApplyHexText()
        {
            if (_updatingEditorControls || !_doc.IsLoaded) return;
            string s = _txtHex.Text.Trim();
            byte parsed;
            if (byte.TryParse(s, System.Globalization.NumberStyles.HexNumber, null, out parsed))
            {
                if (_doc.GetByte(_hexGrid.SelectedOffset) != parsed)
                {
                    _doc.SetByte(_hexGrid.SelectedOffset, parsed);
                    _hexGrid.Invalidate();
                    UpdateUiState();
                    return;
                }
            }
            UpdateSelectedByteEditor();
        }

        private void ApplyBinText()
        {
            if (_updatingEditorControls || !_doc.IsLoaded) return;
            string s = _txtBin.Text.Trim();
            if (s.Length >= 1 && s.Length <= 8)
            {
                bool valid = true;
                int value = 0;
                for (int i = 0; i < s.Length; i++)
                {
                    if (s[i] == '0')
                    {
                        value <<= 1;
                    }
                    else if (s[i] == '1')
                    {
                        value = (value << 1) | 1;
                    }
                    else
                    {
                        valid = false;
                        break;
                    }
                }
                if (valid)
                {
                    byte b = (byte)value;
                    if (_doc.GetByte(_hexGrid.SelectedOffset) != b)
                    {
                        _doc.SetByte(_hexGrid.SelectedOffset, b);
                        _hexGrid.Invalidate();
                        UpdateUiState();
                        return;
                    }
                }
            }
            UpdateSelectedByteEditor();
        }

        private void ApplyDecText()
        {
            if (_updatingEditorControls || !_doc.IsLoaded) return;
            string s = _txtDec.Text.Trim();
            byte parsed;
            if (byte.TryParse(s, out parsed))
            {
                if (_doc.GetByte(_hexGrid.SelectedOffset) != parsed)
                {
                    _doc.SetByte(_hexGrid.SelectedOffset, parsed);
                    _hexGrid.Invalidate();
                    UpdateUiState();
                    return;
                }
            }
            UpdateSelectedByteEditor();
        }

        private void OnBitNotClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;
            int off = _hexGrid.SelectedOffset;
            _doc.SetByte(off, (byte)(~_doc.GetByte(off)));
            _hexGrid.Invalidate();
            UpdateUiState();
        }

        private void OnBitShlClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;
            int off = _hexGrid.SelectedOffset;
            _doc.SetByte(off, (byte)(_doc.GetByte(off) << 1));
            _hexGrid.Invalidate();
            UpdateUiState();
        }

        private void OnBitShrClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;
            int off = _hexGrid.SelectedOffset;
            _doc.SetByte(off, (byte)(_doc.GetByte(off) >> 1));
            _hexGrid.Invalidate();
            UpdateUiState();
        }

        private void OnByteZeroClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;
            _doc.SetByte(_hexGrid.SelectedOffset, 0x00);
            _hexGrid.Invalidate();
            UpdateUiState();
        }

        private void OnByteFFClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;
            _doc.SetByte(_hexGrid.SelectedOffset, 0xFF);
            _hexGrid.Invalidate();
            UpdateUiState();
        }

        private void OnByteRevertClick(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded) return;
            _doc.RevertByte(_hexGrid.SelectedOffset);
            _hexGrid.Invalidate();
            UpdateUiState();
        }

        private void OnPartitionRowSelected(object sender, EventArgs e)
        {
            if (!_doc.IsLoaded || _lvPartitions.SelectedItems.Count == 0) return;
            object tag = _lvPartitions.SelectedItems[0].Tag;
            if (tag is int)
            {
                _hexGrid.SelectedOffset = (int)tag;
            }
        }

        private void UpdateUiState()
        {
            bool loaded = _doc.IsLoaded;
            List<ByteDiff> diffs = _doc.GetDiffs();
            bool hasChanges = diffs.Count > 0;

            _btnSaveBackup.Enabled = loaded;
            _btnRestoreOverlay.Enabled = loaded;
            _btnRevertAll.Enabled = loaded && hasChanges;
            _btnWriteDrive.Enabled = loaded && _doc.IsPhysicalDrive && hasChanges;

            for (int i = 0; i < 8; i++) _bitButtons[i].Enabled = loaded;
            _txtHex.Enabled = loaded;
            _txtBin.Enabled = loaded;
            _txtDec.Enabled = loaded;
            _btnBitNot.Enabled = loaded;
            _btnBitShl.Enabled = loaded;
            _btnBitShr.Enabled = loaded;
            _btnByteZero.Enabled = loaded;
            _btnByteFF.Enabled = loaded;
            _btnByteRevert.Enabled = loaded;

            UpdateSelectedByteEditor();
            UpdateMbrInspector();

            if (!loaded)
            {
                _stsSource.Text = "Hazır — Bir fiziksel disk seçip 'MBR Oku' tıklayın";
                _stsChanges.Text = "Değişiklik yok";
                _stsChanges.ForeColor = SystemColors.ControlText;
            }
            else
            {
                string mode = _doc.IsPhysicalDrive
                    ? string.Format("Fiziksel Disk: {0} ({1}, {2} B/sektör)", _doc.SourceLabel, _loadedDrive != null ? _loadedDrive.Model : "", _doc.SectorSize)
                    : string.Format("Dosya Modu: {0} (salt dosya düzenleme)", _doc.SourceLabel);
                _stsSource.Text = mode;

                if (hasChanges)
                {
                    int bitCount = 0;
                    for (int i = 0; i < diffs.Count; i++) bitCount += diffs[i].FlippedBitCount;
                    _stsChanges.Text = string.Format("Değiştirildi: {0} bayt, {1} bit", diffs.Count, bitCount);
                    _stsChanges.ForeColor = Color.FromArgb(190, 40, 20);
                }
                else
                {
                    _stsChanges.Text = "Değişiklik yok";
                    _stsChanges.ForeColor = Color.DarkGreen;
                }
            }
        }

        private void UpdateSelectedByteEditor()
        {
            _updatingEditorControls = true;
            try
            {
                if (!_doc.IsLoaded)
                {
                    _lblSelOffset.Text = "Ofset: -";
                    _lblSelRegion.Text = "Bölge: -";
                    _lblSelField.Text = "Alan: -";
                    _lblSelOrigCompare.Text = "Orijinal: -";
                    _txtHex.Text = "";
                    _txtBin.Text = "";
                    _txtDec.Text = "";
                    _lblSignedAscii.Text = "";
                    for (int i = 0; i < 8; i++)
                    {
                        _bitButtons[i].Text = "-";
                        _bitButtons[i].BackColor = Color.FromArgb(235, 238, 242);
                        _bitButtons[i].ForeColor = Color.Gray;
                        _bitButtons[i].FlatAppearance.BorderColor = Color.Silver;
                    }
                    return;
                }

                int off = _hexGrid.SelectedOffset;
                byte val = _doc.GetByte(off);
                byte orig = _doc.GetOriginalByte(off);
                bool mod = (val != orig);

                _lblSelOffset.Text = string.Format("Ofset: 0x{0:X3}  (Bayt {1} / 511)", off, off);
                _lblSelRegion.Text = "Bölge: " + MbrDocument.GetRegionName(MbrDocument.GetRegion(off));
                _lblSelField.Text = MbrDocument.GetFieldDescription(off);

                if (mod)
                {
                    _lblSelOrigCompare.Text = string.Format("Orijinal: 0x{0:X2} ({1})  →  Yeni: 0x{2:X2} ({3})",
                        orig, MbrDocument.ToBinaryString(orig), val, MbrDocument.ToBinaryString(val));
                    _lblSelOrigCompare.ForeColor = Color.FromArgb(185, 40, 15);
                }
                else
                {
                    _lblSelOrigCompare.Text = string.Format("Orijinal: 0x{0:X2} ({1})  [Değiştirilmedi]",
                        orig, MbrDocument.ToBinaryString(orig));
                    _lblSelOrigCompare.ForeColor = Color.FromArgb(65, 85, 70);
                }

                for (int bit = 0; bit < 8; bit++)
                {
                    bool isOne = _doc.GetBit(off, bit);
                    bool bitMod = _doc.IsBitModified(off, bit);
                    Button btn = _bitButtons[bit];

                    btn.Text = isOne ? "1" : "0";
                    if (bitMod)
                    {
                        btn.BackColor = isOne ? Color.FromArgb(225, 95, 25) : Color.FromArgb(255, 224, 196);
                        btn.ForeColor = isOne ? Color.White : Color.FromArgb(165, 45, 0);
                        btn.FlatAppearance.BorderColor = Color.FromArgb(190, 45, 10);
                    }
                    else
                    {
                        btn.BackColor = isOne ? Color.FromArgb(30, 105, 215) : Color.FromArgb(242, 245, 250);
                        btn.ForeColor = isOne ? Color.White : Color.FromArgb(60, 72, 90);
                        btn.FlatAppearance.BorderColor = isOne ? Color.FromArgb(20, 75, 170) : Color.FromArgb(185, 195, 210);
                    }
                }

                _txtHex.Text = string.Format("{0:X2}", val);
                _txtBin.Text = MbrDocument.ToBinaryString(val);
                _txtDec.Text = val.ToString();
                sbyte signedVal = unchecked((sbyte)val);
                char asciiChar = (val >= 32 && val <= 126) ? (char)val : '.';
                _lblSignedAscii.Text = string.Format("{0} '{1}'", signedVal, asciiChar);
                _btnByteRevert.Enabled = mod;
            }
            finally
            {
                _updatingEditorControls = false;
            }
        }

        private void UpdateMbrInspector()
        {
            _lvPartitions.Items.Clear();
            if (!_doc.IsLoaded)
            {
                _lblDiskSigVal.Text = "-";
                _lblBootSigVal.Text = "-";
                _lblBootSigVal.ForeColor = SystemColors.ControlText;
                _lblGptStatus.Text = "";
                return;
            }

            _lblDiskSigVal.Text = string.Format("0x{0:X8}", _doc.DiskSignature);

            if (_doc.HasValidBootSignature)
            {
                _lblBootSigVal.Text = "0x55 0xAA  (GEÇERLİ)";
                _lblBootSigVal.ForeColor = Color.DarkGreen;
            }
            else
            {
                _lblBootSigVal.Text = string.Format("0x{0:X2} 0x{1:X2}  (GEÇERSİZ! 55 AA olmalı)",
                    _doc.GetByte(0x1FE), _doc.GetByte(0x1FF));
                _lblBootSigVal.ForeColor = Color.FromArgb(195, 25, 20);
            }

            _lblGptStatus.Text = _doc.IsGptProtectiveMbr
                ? "Bilgi: GPT Koruyucu MBR (0xEE) tespit edildi."
                : "Standart MBR bölüm tablosu.";

            PartitionEntry[] parts = _doc.ParsePartitions();
            for (int i = 0; i < parts.Length; i++)
            {
                PartitionEntry p = parts[i];
                ListViewItem item = new ListViewItem(p.Index.ToString());
                item.Tag = p.Offset;

                string statusText = p.Status == 0x80 ? "Aktif" : (p.Status == 0x00 ? "Pasif" : string.Format("0x{0:X2}", p.Status));
                item.SubItems.Add(statusText);
                item.SubItems.Add(string.Format("0x{0:X2} {1}", p.PartitionType, p.TypeName));
                item.SubItems.Add(p.StartLba.ToString());
                item.SubItems.Add(p.SectorCount.ToString());
                item.SubItems.Add(p.FormatSize(_doc.SectorSize));

                if (p.IsEmpty)
                {
                    item.ForeColor = Color.Gray;
                }
                else if (p.IsBootable)
                {
                    item.ForeColor = Color.FromArgb(15, 95, 45);
                }

                _lvPartitions.Items.Add(item);
            }
        }

        private static byte[] ReadFirst512Bytes(string filePath)
        {
            byte[] all = File.ReadAllBytes(filePath);
            if (all.Length < MbrDocument.MbrSize)
            {
                throw new IOException(string.Format("Dosya çok küçük ({0} bayt). En az 512 bayt olmalıdır.", all.Length));
            }
            byte[] mbr = new byte[MbrDocument.MbrSize];
            Array.Copy(all, 0, mbr, 0, MbrDocument.MbrSize);
            return mbr;
        }
    }
}
