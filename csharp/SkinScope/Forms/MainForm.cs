using SkinScope.Models;
using SkinScope.Services;

namespace SkinScope.Forms;

public partial class MainForm : Form
{
    private readonly WebcamService _webcam = new();
    private readonly DiseaseDb _diseaseDb;
    private readonly SkinDetector? _detector;
    private Bitmap? _capturedBitmap;

    private DateTime _fpsAnchor = DateTime.UtcNow;
    private int _frameCounter;

    public MainForm()
    {
        InitializeComponent();
        _diseaseDb = LoadDiseaseDb();
        _detector = LoadDetector();
        UpdateStatus($"DB 로드 완료: {_diseaseDb.Count}개 질환"
            + (_detector is null ? " · 모델 없음(분석 비활성)" : " · 모델 로드 완료"));
        _webcam.FrameArrived += OnFrameArrived;
        _webcam.Error += OnWebcamError;
        _webcam.StatusChanged += OnWebcamStatus;
    }

    private void OnWebcamStatus(object? sender, string message)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() => UpdateStatus(message));
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);

        // SplitContainer 크기 의존 속성은 폼 로드 후(=실제 Width 확보 후)에 설정해야 충돌 없음.
        // 디자이너가 InitializeComponent를 파싱할 수 있도록 람다 대신 OnLoad에 둠.
        _split.Panel1MinSize = 400;
        _split.Panel2MinSize = 180;
        _split.SplitterDistance = (int)(_split.Width * 0.62);

        _webcam.Start(0);
        _btnCapture.Enabled = true;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _webcam.FrameArrived -= OnFrameArrived;
        _webcam.Error -= OnWebcamError;
        _webcam.StatusChanged -= OnWebcamStatus;
        _webcam.Stop();
        _webcam.Dispose();
        _detector?.Dispose();

        _picView.Image?.Dispose();
        _picView.Image = null;
        _capturedBitmap?.Dispose();
        _capturedBitmap = null;

        base.OnFormClosing(e);
    }

    private DiseaseDb LoadDiseaseDb()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "disease_db.txt");
        try
        {
            return DiseaseDb.LoadFromFile(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"질환 DB 로드 실패: {ex.Message}\n\n경로: {path}",
                "DB 로드 오류",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return DiseaseDb.LoadFromFile(CreateEmptyDb());
        }
    }

    private SkinDetector? LoadDetector()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "best.onnx");
        try
        {
            return new SkinDetector(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"추론 모델 로드 실패: {ex.Message}\n\n경로: {path}\n분석 기능 없이 실행됩니다.",
                "모델 로드 오류",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return null;
        }
    }

    private static string CreateEmptyDb()
    {
        // DB 파일이 없을 때 빈 DB로 폼이 죽지 않도록 임시 파일 생성.
        var tmp = Path.Combine(Path.GetTempPath(), "skinscope_empty_db.txt");
        if (!File.Exists(tmp)) File.WriteAllText(tmp, string.Empty);
        return tmp;
    }

    private void OnFrameArrived(object? sender, Bitmap frame)
    {
        if (IsDisposed || !IsHandleCreated)
        {
            frame.Dispose();
            return;
        }

        BeginInvoke(() =>
        {
            // 촬상 모드에서는 라이브 프레임 표시를 멈춤.
            if (_capturedBitmap is not null)
            {
                frame.Dispose();
                return;
            }

            var previous = _picView.Image;
            _picView.Image = frame;
            previous?.Dispose();

            UpdateFps();
        });
    }

    private void UpdateFps()
    {
        _frameCounter++;
        var elapsed = (DateTime.UtcNow - _fpsAnchor).TotalSeconds;
        if (elapsed >= 1.0)
        {
            var fps = _frameCounter / elapsed;
            _lblFps.Text = $"FPS: {fps:F1}";
            _frameCounter = 0;
            _fpsAnchor = DateTime.UtcNow;
        }
    }

    private void OnWebcamError(object? sender, string message)
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            UpdateStatus($"카메라 오류: {message}");
            MessageBox.Show(message, "웹캠 오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        });
    }

    private void OnCaptureClick(object? sender, EventArgs e)
    {
        if (_capturedBitmap is not null)
        {
            _capturedBitmap.Dispose();
            _capturedBitmap = null;
            // 분석 박스가 그려진 정지 이미지를 비워 라이브 모드 복귀를 명확히 표시.
            // 웹캠이 있으면 다음 프레임이, 없으면 검은 화면이 표시됨.
            _picView.Image?.Dispose();
            _picView.Image = null;
            _btnCapture.Text = "촬상";
            _btnAnalyze.Enabled = false;
            ClearResultPanel();
            UpdateStatus("라이브 모드");
            return;
        }

        if (_picView.Image is not Bitmap current)
        {
            UpdateStatus("표시 중인 프레임이 없습니다.");
            return;
        }

        _capturedBitmap = new Bitmap(current);
        _picView.Image?.Dispose();
        _picView.Image = (Bitmap)_capturedBitmap.Clone();
        _btnCapture.Text = "재촬상";
        _btnAnalyze.Enabled = true;
        UpdateStatus("촬상 완료. '분석' 버튼을 눌러 검출하세요.");
    }

    private void OnOpenImageClick(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "분석할 이미지 열기",
            Filter = "이미지 파일|*.jpg;*.jpeg;*.png;*.bmp;*.gif|모든 파일|*.*",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        Bitmap loaded;
        try
        {
            // OpenFileDialog가 잡고 있는 스트림에 묶이지 않도록 즉시 메모리로 복제.
            using var source = new Bitmap(dialog.FileName);
            loaded = new Bitmap(source);
        }
        catch (Exception ex)
        {
            UpdateStatus("이미지 열기 실패");
            MessageBox.Show(
                $"이미지를 열 수 없습니다: {ex.Message}",
                "이미지 열기 오류",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        // 불러온 이미지를 촬상 결과와 동일하게 취급 → 라이브 프레임 중단 + 분석 활성화.
        _capturedBitmap?.Dispose();
        _capturedBitmap = loaded;
        _picView.Image?.Dispose();
        _picView.Image = (Bitmap)_capturedBitmap.Clone();
        _btnCapture.Text = "재촬상";
        _btnAnalyze.Enabled = true;
        ClearResultPanel();

        UpdateStatus($"이미지 불러옴: {Path.GetFileName(dialog.FileName)} — '분석' 버튼을 눌러 검출하세요.");

        // 불러온 이미지를 곧바로 분석 실행.
        OnAnalyzeClick(sender, e);
    }

    private void OnAnalyzeClick(object? sender, EventArgs e)
    {
        if (_capturedBitmap is null) return;
        if (_detector is null)
        {
            UpdateStatus("추론 모델이 없어 분석할 수 없습니다.");
            return;
        }

        UpdateStatus("분석 중...");
        IReadOnlyList<Detection> detections;
        try
        {
            detections = _detector.Detect(_capturedBitmap);
        }
        catch (Exception ex)
        {
            UpdateStatus("분석 실패");
            MessageBox.Show($"추론 중 오류: {ex.Message}", "분석 오류",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        if (detections.Count == 0)
        {
            ClearResultPanel();
            _lblDiseaseName.Text = "검출된 질환 없음";
            // 박스 없는 원본 표시
            _picView.Image?.Dispose();
            _picView.Image = (Bitmap)_capturedBitmap.Clone();
            UpdateStatus("분석 완료: 검출된 질환이 없습니다.");
            return;
        }

        // 검출 결과를 DB와 매칭하고 신뢰도 최상위 항목을 결과 패널에 표시.
        var top = detections[0] with { Info = _diseaseDb.Lookup(detections[0].ClassName) };
        ShowDetection(top);
        DrawDetections(detections);
        UpdateStatus($"분석 완료: {detections.Count}건 검출 · 최상위 {top.ClassName} ({top.Confidence:P1})");
    }

    private void DrawDetections(IReadOnlyList<Detection> detections)
    {
        if (_capturedBitmap is null) return;

        var canvas = (Bitmap)_capturedBitmap.Clone();
        using (var g = Graphics.FromImage(canvas))
        {
            float thickness = Math.Max(2f, canvas.Width / 320f);
            using var font = new Font("맑은 고딕", Math.Max(10f, canvas.Width / 80f), FontStyle.Bold);
            foreach (var d in detections)
            {
                var info = _diseaseDb.Lookup(d.ClassName);
                var color = SeverityColors.For(info?.Severity ?? Severity.Unknown);
                using var pen = new Pen(color, thickness);
                g.DrawRectangle(pen, d.X1, d.Y1, d.Width, d.Height);

                var label = $"{d.ClassName} {d.Confidence:P0}";
                var size = g.MeasureString(label, font);
                using var bg = new SolidBrush(color);
                float ly = Math.Max(0, d.Y1 - size.Height);
                g.FillRectangle(bg, d.X1, ly, size.Width, size.Height);
                g.DrawString(label, font, Brushes.White, d.X1, ly);
            }
        }

        _picView.Image?.Dispose();
        _picView.Image = canvas;
    }

    private void ShowDetection(Detection d)
    {
        _lblDiseaseName.Text = d.ClassName;
        _lblConfidence.Text = $"신뢰도: {d.Confidence:P1}";

        var severity = d.Info?.Severity ?? Severity.Unknown;
        _pnlSeverity.BackColor = SeverityColors.For(severity);
        _lblSeverity.Text = d.Info?.SeverityLabel ?? "DB 매칭 없음";

        _txtCare.Text = d.Info?.Care ?? "(자가관리법 정보 없음)";
        _lblHospital.Text = d.Info?.Hospital ?? "(병원 권장 정보 없음)";
    }

    private void ClearResultPanel()
    {
        _lblDiseaseName.Text = "검출 결과 없음";
        _lblConfidence.Text = "신뢰도: -";
        _lblSeverity.Text = "분석 대기 중";
        _pnlSeverity.BackColor = SystemColors.Control;
        _txtCare.Text = string.Empty;
        _lblHospital.Text = string.Empty;
    }

    private void UpdateStatus(string message)
    {
        if (IsDisposed) return;
        _lblStatus.Text = message;
    }
}
