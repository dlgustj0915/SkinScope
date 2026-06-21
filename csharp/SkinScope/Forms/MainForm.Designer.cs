#nullable enable
namespace SkinScope.Forms;

partial class MainForm
{
    private System.ComponentModel.IContainer? components = null;

    private SplitContainer _split = null!;
    private PictureBox _picView = null!;
    private Panel _pnlControls = null!;
    private Button _btnCapture = null!;
    private Button _btnOpenImage = null!;
    private Button _btnAnalyze = null!;
    private GroupBox _grpResult = null!;
    private TableLayoutPanel _resultLayout = null!;
    private Label _lblDiseaseName = null!;
    private Label _lblConfidence = null!;
    private Panel _pnlSeverity = null!;
    private Label _lblSeverity = null!;
    private Label _lblCareTitle = null!;
    private TextBox _txtCare = null!;
    private Label _lblHospitalTitle = null!;
    private Label _lblHospital = null!;
    private StatusStrip _statusStrip = null!;
    private ToolStripStatusLabel _lblStatus = null!;
    private ToolStripStatusLabel _lblFps = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new System.ComponentModel.Container();
        SuspendLayout();

        // Panel1MinSize / Panel2MinSize / SplitterDistance는 컨트롤이 부모에 부착되어
        // 실제 너비를 가질 때만 안전하게 설정 가능 (생성 시점엔 기본 150px라 충돌).
        _split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            FixedPanel = FixedPanel.Panel2,
        };

        _picView = new PictureBox
        {
            Dock = DockStyle.Fill,
            BackColor = Color.Black,
            SizeMode = PictureBoxSizeMode.Zoom,
        };

        _pnlControls = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 64,
            Padding = new Padding(12, 12, 12, 12),
            BackColor = Color.FromArgb(236, 240, 241),
        };

        _btnCapture = new Button
        {
            Text = "촬상",
            Dock = DockStyle.Left,
            Width = 140,
            Font = new Font("맑은 고딕", 11f, FontStyle.Bold),
            BackColor = Color.FromArgb(52, 152, 219),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Enabled = false,
            Cursor = Cursors.Hand,
        };
        _btnCapture.FlatAppearance.BorderSize = 0;
        _btnCapture.Click += OnCaptureClick;

        _btnOpenImage = new Button
        {
            Text = "이미지 열기",
            Dock = DockStyle.Left,
            Width = 140,
            Font = new Font("맑은 고딕", 11f, FontStyle.Bold),
            BackColor = Color.FromArgb(155, 89, 182),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
        };
        _btnOpenImage.FlatAppearance.BorderSize = 0;
        _btnOpenImage.Click += OnOpenImageClick;

        _btnAnalyze = new Button
        {
            Text = "분석",
            Dock = DockStyle.Right,
            Width = 140,
            Font = new Font("맑은 고딕", 11f, FontStyle.Bold),
            BackColor = Color.FromArgb(46, 204, 113),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Enabled = false,
            Cursor = Cursors.Hand,
        };
        _btnAnalyze.FlatAppearance.BorderSize = 0;
        _btnAnalyze.Click += OnAnalyzeClick;

        // Dock 처리는 Add 역순 — Bottom 패널을 먼저 add해야 PictureBox가 위쪽 영역만 차지.
        _pnlControls.Controls.Add(_btnAnalyze);
        _pnlControls.Controls.Add(_btnOpenImage);
        _pnlControls.Controls.Add(_btnCapture);
        _split.Panel1.Controls.Add(_picView);
        _split.Panel1.Controls.Add(_pnlControls);

        _grpResult = new GroupBox
        {
            Text = "검출 결과",
            Dock = DockStyle.Fill,
            Padding = new Padding(14, 18, 14, 14),
            Font = new Font("맑은 고딕", 10f, FontStyle.Bold),
        };

        _resultLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 7,
        };
        _resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));   // 질환명
        _resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));   // 신뢰도
        _resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));   // 난이도 색상바
        _resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));   // 자가관리 라벨
        _resultLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));  // 자가관리 텍스트
        _resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));   // 병원 권장 라벨
        _resultLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 90));   // 병원 권장 텍스트

        _lblDiseaseName = new Label
        {
            Text = "검출 결과 없음",
            Dock = DockStyle.Fill,
            Font = new Font("맑은 고딕", 18f, FontStyle.Bold),
            ForeColor = Color.FromArgb(44, 62, 80),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _lblConfidence = new Label
        {
            Text = "신뢰도: -",
            Dock = DockStyle.Fill,
            Font = new Font("맑은 고딕", 11f),
            ForeColor = Color.FromArgb(127, 140, 141),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _pnlSeverity = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = SystemColors.Control,
            Margin = new Padding(0, 6, 0, 6),
        };
        _lblSeverity = new Label
        {
            Text = "분석 대기 중",
            Dock = DockStyle.Fill,
            Font = new Font("맑은 고딕", 14f, FontStyle.Bold),
            ForeColor = Color.White,
            TextAlign = ContentAlignment.MiddleCenter,
        };
        _pnlSeverity.Controls.Add(_lblSeverity);

        _lblCareTitle = new Label
        {
            Text = "■ 자가 관리법",
            Dock = DockStyle.Fill,
            Font = new Font("맑은 고딕", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(52, 73, 94),
            TextAlign = ContentAlignment.BottomLeft,
        };

        _txtCare = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("맑은 고딕", 10f),
            ScrollBars = ScrollBars.Vertical,
            BackColor = Color.FromArgb(248, 249, 250),
            Margin = new Padding(0, 4, 0, 8),
        };

        _lblHospitalTitle = new Label
        {
            Text = "■ 병원 방문 권장",
            Dock = DockStyle.Fill,
            Font = new Font("맑은 고딕", 10f, FontStyle.Bold),
            ForeColor = Color.FromArgb(52, 73, 94),
            TextAlign = ContentAlignment.BottomLeft,
        };

        _lblHospital = new Label
        {
            Text = "",
            Dock = DockStyle.Fill,
            Font = new Font("맑은 고딕", 11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(192, 57, 43),
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _resultLayout.Controls.Add(_lblDiseaseName, 0, 0);
        _resultLayout.Controls.Add(_lblConfidence, 0, 1);
        _resultLayout.Controls.Add(_pnlSeverity, 0, 2);
        _resultLayout.Controls.Add(_lblCareTitle, 0, 3);
        _resultLayout.Controls.Add(_txtCare, 0, 4);
        _resultLayout.Controls.Add(_lblHospitalTitle, 0, 5);
        _resultLayout.Controls.Add(_lblHospital, 0, 6);

        _grpResult.Controls.Add(_resultLayout);
        _split.Panel2.Controls.Add(_grpResult);

        _statusStrip = new StatusStrip
        {
            BackColor = Color.FromArgb(44, 62, 80),
            ForeColor = Color.White,
            SizingGrip = false,
        };
        _lblStatus = new ToolStripStatusLabel
        {
            Text = "준비됨",
            Spring = true,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Color.White,
        };
        _lblFps = new ToolStripStatusLabel
        {
            Text = "FPS: -",
            ForeColor = Color.FromArgb(127, 255, 0),
        };
        _statusStrip.Items.AddRange(new ToolStripItem[] { _lblStatus, _lblFps });

        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1280, 800);
        Controls.Add(_split);
        Controls.Add(_statusStrip);
        Font = new Font("맑은 고딕", 9f);
        StartPosition = FormStartPosition.CenterScreen;
        Text = "SkinScope - 인공지능으로 확인하는 나의 피부건강";
        MinimumSize = new Size(1100, 720);
        BackColor = Color.White;

        ResumeLayout(false);
        PerformLayout();
    }
}
