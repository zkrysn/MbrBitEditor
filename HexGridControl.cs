using System;
using System.Drawing;
using System.Windows.Forms;

namespace MbrBitEditor
{
    public sealed class HexGridControl : Control
    {
        private MbrDocument _document;
        private int _selectedOffset;
        private bool _waitingSecondNibble;
        private byte _firstNibbleValue;
        private int _scrollRow;

        private readonly Font _monoFont;
        private readonly Font _monoBoldFont;
        private readonly VScrollBar _vScroll;

        private const int Rows = 32; // 32 * 16 = 512 bytes
        private const int Cols = 16;
        private const int HeaderHeight = 24;
        private const int RowHeight = 20;
        private const int OffsetColWidth = 58;
        private const int ByteCellWidth = 26;
        private const int GroupGap = 8;
        private const int AsciiGap = 14;
        private const int AsciiCharWidth = 9;
        private const int LeftPad = 8;

        public event EventHandler SelectedOffsetChanged;
        public event EventHandler ByteEdited;

        public HexGridControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint
                | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw
                | ControlStyles.Selectable, true);

            BackColor = Color.White;
            Font = new Font("Consolas", 9.5f, FontStyle.Regular);
            _monoFont = new Font("Consolas", 9.5f, FontStyle.Regular);
            _monoBoldFont = new Font("Consolas", 9.5f, FontStyle.Bold);

            _vScroll = new VScrollBar();
            _vScroll.Dock = DockStyle.Right;
            _vScroll.SmallChange = 1;
            _vScroll.LargeChange = 8;
            _vScroll.Scroll += OnVScroll;
            Controls.Add(_vScroll);

            UpdateScrollBar();
        }

        public MbrDocument Document
        {
            get { return _document; }
            set
            {
                _document = value;
                _waitingSecondNibble = false;
                Invalidate();
            }
        }

        public int SelectedOffset
        {
            get { return _selectedOffset; }
            set
            {
                int clamped = value;
                if (clamped < 0) clamped = 0;
                if (clamped >= MbrDocument.MbrSize) clamped = MbrDocument.MbrSize - 1;
                if (_selectedOffset != clamped)
                {
                    _selectedOffset = clamped;
                    _waitingSecondNibble = false;
                    EnsureSelectedVisible();
                    Invalidate();
                    OnSelectedOffsetChanged();
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_monoFont != null) _monoFont.Dispose();
                if (_monoBoldFont != null) _monoBoldFont.Dispose();
            }
            base.Dispose(disposing);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateScrollBar();
            Invalidate();
        }

        private int VisibleRows
        {
            get
            {
                int avail = ClientSize.Height - HeaderHeight - 4;
                int count = avail / RowHeight;
                return count < 1 ? 1 : count;
            }
        }

        private void UpdateScrollBar()
        {
            int vis = VisibleRows;
            if (vis >= Rows)
            {
                _scrollRow = 0;
                _vScroll.Visible = false;
            }
            else
            {
                _vScroll.Visible = true;
                _vScroll.Minimum = 0;
                _vScroll.Maximum = Rows - 1;
                _vScroll.LargeChange = vis;
                int maxScroll = Rows - vis;
                if (_scrollRow > maxScroll) _scrollRow = maxScroll;
                if (_scrollRow < 0) _scrollRow = 0;
                _vScroll.Value = _scrollRow;
            }
        }

        private void EnsureSelectedVisible()
        {
            int row = _selectedOffset / Cols;
            int vis = VisibleRows;
            if (vis >= Rows) return;

            if (row < _scrollRow)
            {
                _scrollRow = row;
                _vScroll.Value = _scrollRow;
            }
            else if (row >= _scrollRow + vis)
            {
                _scrollRow = row - vis + 1;
                int maxScroll = Rows - vis;
                if (_scrollRow > maxScroll) _scrollRow = maxScroll;
                _vScroll.Value = _scrollRow;
            }
        }

        private void OnVScroll(object sender, ScrollEventArgs e)
        {
            int maxScroll = Math.Max(0, Rows - VisibleRows);
            _scrollRow = Math.Min(e.NewValue, maxScroll);
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!_vScroll.Visible) return;
            int deltaRows = -(e.Delta / 120) * 3;
            int maxScroll = Math.Max(0, Rows - VisibleRows);
            int next = _scrollRow + deltaRows;
            if (next < 0) next = 0;
            if (next > maxScroll) next = maxScroll;
            if (next != _scrollRow)
            {
                _scrollRow = next;
                _vScroll.Value = _scrollRow;
                Invalidate();
            }
        }

        private int GetByteColumnX(int col)
        {
            int x = LeftPad + OffsetColWidth + (col * ByteCellWidth);
            if (col >= 8) x += GroupGap;
            return x;
        }

        private int GetAsciiStartX()
        {
            return LeftPad + OffsetColWidth + (Cols * ByteCellWidth) + GroupGap + AsciiGap;
        }

        public static Color GetRegionBackColor(MbrRegion region)
        {
            switch (region)
            {
                case MbrRegion.BootstrapCode: return Color.FromArgb(245, 248, 252);
                case MbrRegion.DiskSignature: return Color.FromArgb(224, 245, 240);
                case MbrRegion.ReservedNull: return Color.FromArgb(236, 236, 240);
                case MbrRegion.Partition1: return Color.FromArgb(232, 244, 255);
                case MbrRegion.Partition2: return Color.FromArgb(235, 250, 235);
                case MbrRegion.Partition3: return Color.FromArgb(255, 244, 228);
                case MbrRegion.Partition4: return Color.FromArgb(247, 234, 255);
                case MbrRegion.BootSignature: return Color.FromArgb(255, 235, 180);
                default: return Color.White;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(Color.White);

            int contentRight = ClientSize.Width - (_vScroll.Visible ? _vScroll.Width : 0);

            // Header bar
            using (SolidBrush headerBg = new SolidBrush(Color.FromArgb(35, 45, 62)))
            {
                g.FillRectangle(headerBg, 0, 0, contentRight, HeaderHeight);
            }

            TextRenderer.DrawText(g, "Ofset", _monoBoldFont, new Rectangle(LeftPad, 3, OffsetColWidth, HeaderHeight - 4),
                Color.FromArgb(190, 205, 225), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            for (int c = 0; c < Cols; c++)
            {
                int cx = GetByteColumnX(c);
                TextRenderer.DrawText(g, string.Format("{0:X2}", c), _monoBoldFont,
                    new Rectangle(cx, 3, ByteCellWidth, HeaderHeight - 4),
                    Color.FromArgb(225, 235, 248), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            int asciiX = GetAsciiStartX();
            TextRenderer.DrawText(g, "ASCII", _monoBoldFont,
                new Rectangle(asciiX, 3, Cols * AsciiCharWidth + 8, HeaderHeight - 4),
                Color.FromArgb(190, 205, 225), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

            if (_document == null || !_document.IsLoaded)
            {
                using (Font msgFont = new Font("Segoe UI", 10f, FontStyle.Regular))
                {
                    TextRenderer.DrawText(g,
                        "Bir fiziksel disk seçip 'MBR Oku' düğmesine tıklayın\r\nveya 'Dosyadan Aç (.bin)' ile bir MBR yedeği yükleyin.",
                        msgFont,
                        new Rectangle(0, HeaderHeight, contentRight, ClientSize.Height - HeaderHeight),
                        Color.DimGray,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
                DrawBorder(g);
                return;
            }

            int visRows = Math.Min(Rows - _scrollRow, VisibleRows + 1);
            using (Pen gridPen = new Pen(Color.FromArgb(230, 234, 240)))
            using (Pen selBorderPen = new Pen(Color.FromArgb(18, 95, 210), 2f))
            using (Pen modBorderPen = new Pen(Color.FromArgb(215, 60, 30), 1.5f))
            using (SolidBrush selFill = new SolidBrush(Color.FromArgb(30, 105, 225)))
            using (SolidBrush modFill = new SolidBrush(Color.FromArgb(255, 216, 198)))
            using (SolidBrush offsetBg = new SolidBrush(Color.FromArgb(244, 246, 250)))
            {
                for (int r = 0; r < visRows; r++)
                {
                    int rowIndex = _scrollRow + r;
                    if (rowIndex >= Rows) break;

                    int y = HeaderHeight + (r * RowHeight);
                    int baseOffset = rowIndex * Cols;

                    // Offset column
                    g.FillRectangle(offsetBg, 0, y, LeftPad + OffsetColWidth - 4, RowHeight);
                    TextRenderer.DrawText(g, string.Format("0x{0:X3}", baseOffset), _monoFont,
                        new Rectangle(LeftPad, y, OffsetColWidth - 6, RowHeight),
                        Color.FromArgb(80, 95, 115), TextFormatFlags.Left | TextFormatFlags.VerticalCenter);

                    // 16 hex cells + ASCII chars
                    for (int c = 0; c < Cols; c++)
                    {
                        int off = baseOffset + c;
                        byte val = _document.GetByte(off);
                        bool isSelected = (off == _selectedOffset);
                        bool isModified = _document.IsByteModified(off);
                        MbrRegion region = MbrDocument.GetRegion(off);

                        int cx = GetByteColumnX(c);
                        Rectangle cellRect = new Rectangle(cx, y + 1, ByteCellWidth - 2, RowHeight - 2);

                        if (isSelected)
                        {
                            g.FillRectangle(selFill, cellRect);
                        }
                        else if (isModified)
                        {
                            g.FillRectangle(modFill, cellRect);
                            g.DrawRectangle(modBorderPen, cellRect.X, cellRect.Y, cellRect.Width - 1, cellRect.Height - 1);
                        }
                        else
                        {
                            using (SolidBrush regBrush = new SolidBrush(GetRegionBackColor(region)))
                            {
                                g.FillRectangle(regBrush, cellRect);
                            }
                        }

                        Color textColor;
                        Font cellFont;
                        if (isSelected)
                        {
                            textColor = Color.White;
                            cellFont = _monoBoldFont;
                        }
                        else if (isModified)
                        {
                            textColor = Color.FromArgb(175, 25, 10);
                            cellFont = _monoBoldFont;
                        }
                        else if (val == 0x00)
                        {
                            textColor = Color.FromArgb(150, 160, 175);
                            cellFont = _monoFont;
                        }
                        else
                        {
                            textColor = Color.FromArgb(25, 35, 50);
                            cellFont = (region == MbrRegion.BootSignature) ? _monoBoldFont : _monoFont;
                        }

                        string hexText = (isSelected && _waitingSecondNibble)
                            ? string.Format("{0:X1}_", _firstNibbleValue)
                            : string.Format("{0:X2}", val);

                        TextRenderer.DrawText(g, hexText, cellFont, cellRect, textColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);

                        if (isSelected && Focused)
                        {
                            g.DrawRectangle(selBorderPen, cellRect.X, cellRect.Y, cellRect.Width - 1, cellRect.Height - 1);
                        }

                        // ASCII cell
                        int ax = asciiX + (c * AsciiCharWidth);
                        Rectangle asciiRect = new Rectangle(ax, y + 1, AsciiCharWidth, RowHeight - 2);
                        if (isSelected)
                        {
                            g.FillRectangle(selFill, asciiRect);
                        }
                        else if (isModified)
                        {
                            g.FillRectangle(modFill, asciiRect);
                        }

                        char ch = (val >= 32 && val <= 126) ? (char)val : '.';
                        Color asciiColor = isSelected ? Color.White : (isModified ? Color.FromArgb(175, 25, 10) : (ch == '.' ? Color.FromArgb(165, 172, 184) : Color.FromArgb(30, 40, 55)));
                        TextRenderer.DrawText(g, ch.ToString(), _monoFont, asciiRect, asciiColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }

                    g.DrawLine(gridPen, 0, y + RowHeight - 1, contentRight, y + RowHeight - 1);
                }

                // Vertical separator before ASCII
                g.DrawLine(gridPen, asciiX - 7, HeaderHeight, asciiX - 7, ClientSize.Height);
            }

            DrawBorder(g);
        }

        private void DrawBorder(Graphics g)
        {
            using (Pen borderPen = new Pen(Focused ? Color.FromArgb(30, 105, 225) : Color.FromArgb(180, 190, 205)))
            {
                g.DrawRectangle(borderPen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (_document == null || !_document.IsLoaded) return;
            if (e.Y < HeaderHeight) return;

            int row = _scrollRow + ((e.Y - HeaderHeight) / RowHeight);
            if (row < 0 || row >= Rows) return;

            // Check hex columns
            for (int c = 0; c < Cols; c++)
            {
                int cx = GetByteColumnX(c);
                if (e.X >= cx && e.X < cx + ByteCellWidth)
                {
                    SelectedOffset = (row * Cols) + c;
                    return;
                }
            }

            // Check ASCII columns
            int asciiX = GetAsciiStartX();
            if (e.X >= asciiX && e.X < asciiX + (Cols * AsciiCharWidth))
            {
                int c = (e.X - asciiX) / AsciiCharWidth;
                if (c >= 0 && c < Cols)
                {
                    SelectedOffset = (row * Cols) + c;
                }
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys code = keyData & Keys.KeyCode;
            if (code == Keys.Left || code == Keys.Right || code == Keys.Up || code == Keys.Down
                || code == Keys.Home || code == Keys.End || code == Keys.PageUp || code == Keys.PageDown)
            {
                return true;
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_document == null || !_document.IsLoaded) return;

            if (e.Control && e.KeyCode == Keys.Z)
            {
                _document.RevertByte(_selectedOffset);
                _waitingSecondNibble = false;
                Invalidate();
                OnByteEdited();
                e.Handled = true;
                return;
            }

            switch (e.KeyCode)
            {
                case Keys.Left:
                    SelectedOffset = _selectedOffset - 1;
                    e.Handled = true;
                    break;
                case Keys.Right:
                    SelectedOffset = _selectedOffset + 1;
                    e.Handled = true;
                    break;
                case Keys.Up:
                    SelectedOffset = _selectedOffset - Cols;
                    e.Handled = true;
                    break;
                case Keys.Down:
                    SelectedOffset = _selectedOffset + Cols;
                    e.Handled = true;
                    break;
                case Keys.Home:
                    SelectedOffset = e.Control ? 0 : (_selectedOffset - (_selectedOffset % Cols));
                    e.Handled = true;
                    break;
                case Keys.End:
                    SelectedOffset = e.Control ? (MbrDocument.MbrSize - 1) : (_selectedOffset - (_selectedOffset % Cols) + (Cols - 1));
                    e.Handled = true;
                    break;
                case Keys.PageUp:
                    SelectedOffset = _selectedOffset - (Cols * 8);
                    e.Handled = true;
                    break;
                case Keys.PageDown:
                    SelectedOffset = _selectedOffset + (Cols * 8);
                    e.Handled = true;
                    break;
                case Keys.Escape:
                    _waitingSecondNibble = false;
                    Invalidate();
                    e.Handled = true;
                    break;
            }
        }

        protected override void OnKeyPress(KeyPressEventArgs e)
        {
            base.OnKeyPress(e);
            if (_document == null || !_document.IsLoaded) return;

            int nibble = ParseHexNibble(e.KeyChar);
            if (nibble < 0) return;

            if (!_waitingSecondNibble)
            {
                _firstNibbleValue = (byte)nibble;
                _waitingSecondNibble = true;
                Invalidate();
            }
            else
            {
                byte newVal = (byte)((_firstNibbleValue << 4) | nibble);
                _document.SetByte(_selectedOffset, newVal);
                _waitingSecondNibble = false;
                Invalidate();
                OnByteEdited();
                if (_selectedOffset < MbrDocument.MbrSize - 1)
                {
                    SelectedOffset = _selectedOffset + 1;
                }
            }
            e.Handled = true;
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            _waitingSecondNibble = false;
            Invalidate();
        }

        private static int ParseHexNibble(char ch)
        {
            if (ch >= '0' && ch <= '9') return ch - '0';
            if (ch >= 'a' && ch <= 'f') return 10 + (ch - 'a');
            if (ch >= 'A' && ch <= 'F') return 10 + (ch - 'A');
            return -1;
        }

        private void OnSelectedOffsetChanged()
        {
            EventHandler handler = SelectedOffsetChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        private void OnByteEdited()
        {
            EventHandler handler = ByteEdited;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
