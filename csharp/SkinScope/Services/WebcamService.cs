using OpenCvSharp;
using OpenCvSharp.Extensions;

namespace SkinScope.Services;

public sealed class WebcamService : IDisposable
{
    private VideoCapture? _capture;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private readonly object _captureLock = new();

    public bool IsRunning => _loop is { IsCompleted: false };

    public event EventHandler<Bitmap>? FrameArrived;
    public event EventHandler<string>? Error;
    public event EventHandler<string>? StatusChanged;

    public void Start(int preferredIndex = 0, int width = 1280, int height = 720)
    {
        if (IsRunning) return;

        // 환경별로 어떤 인덱스/백엔드 조합이 동작하는지 다르므로 자동 탐색.
        var indices = new List<int> { preferredIndex };
        foreach (var i in new[] { 0, 1, 2, 3 })
            if (!indices.Contains(i)) indices.Add(i);

        var backends = new (VideoCaptureAPIs Api, string Label)[]
        {
            (VideoCaptureAPIs.DSHOW, "DSHOW"),
            (VideoCaptureAPIs.MSMF, "MSMF"),
        };

        var attempts = new List<string>();

        foreach (var (api, label) in backends)
        {
            foreach (var idx in indices)
            {
                attempts.Add($"#{idx}/{label}");
                var cap = new VideoCapture(idx, api);
                if (!cap.IsOpened())
                {
                    cap.Dispose();
                    continue;
                }

                // IsOpened가 true여도 첫 프레임이 안 들어오는 경우가 있어 실측으로 검증.
                if (!ProbeFirstFrame(cap))
                {
                    cap.Dispose();
                    continue;
                }

                cap.Set(VideoCaptureProperties.FrameWidth, width);
                cap.Set(VideoCaptureProperties.FrameHeight, height);
                _capture = cap;

                StatusChanged?.Invoke(this, $"카메라 #{idx} ({label}) 연결 성공");
                _cts = new CancellationTokenSource();
                var token = _cts.Token;
                _loop = Task.Run(() => CaptureLoop(token), token);
                return;
            }
        }

        Error?.Invoke(this,
            $"사용 가능한 카메라를 찾지 못했습니다. (시도: {string.Join(", ", attempts)})\n\n" +
            "확인 사항:\n" +
            "1) 다른 앱(Zoom, Teams, 카메라 앱 등)이 웹캠을 사용 중인지\n" +
            "2) Windows 설정 → 개인 정보 → 카메라 → '데스크톱 앱이 카메라에 액세스하도록 허용' 켜짐 여부\n" +
            "3) 노트북의 카메라 셔터/Fn 키로 카메라가 꺼져 있는지");
    }

    private static bool ProbeFirstFrame(VideoCapture cap)
    {
        using var probe = new Mat();
        for (int retry = 0; retry < 10; retry++)
        {
            if (cap.Read(probe) && !probe.Empty()) return true;
            Thread.Sleep(100);
        }
        return false;
    }

    public void Stop()
    {
        try
        {
            _cts?.Cancel();
            _loop?.Wait(TimeSpan.FromMilliseconds(800));
        }
        catch
        {
            // 정상적인 취소·shutdown 경로의 예외는 무시.
        }

        lock (_captureLock)
        {
            _capture?.Release();
            _capture?.Dispose();
            _capture = null;
        }

        _cts?.Dispose();
        _cts = null;
        _loop = null;
    }

    public Bitmap? CaptureSingleFrame()
    {
        lock (_captureLock)
        {
            if (_capture is null || !_capture.IsOpened()) return null;
            using var mat = new Mat();
            return _capture.Read(mat) && !mat.Empty()
                ? BitmapConverter.ToBitmap(mat)
                : null;
        }
    }

    private void CaptureLoop(CancellationToken token)
    {
        using var frame = new Mat();
        while (!token.IsCancellationRequested)
        {
            bool ok;
            lock (_captureLock)
            {
                if (_capture is null) break;
                ok = _capture.Read(frame) && !frame.Empty();
            }

            if (!ok)
            {
                Thread.Sleep(15);
                continue;
            }

            // 새 Bitmap의 소유권은 구독자(MainForm)에게 이관 — 사용 후 Dispose 책임.
            try
            {
                var bmp = BitmapConverter.ToBitmap(frame);
                FrameArrived?.Invoke(this, bmp);
            }
            catch (Exception ex)
            {
                Error?.Invoke(this, $"프레임 변환 실패: {ex.Message}");
                Thread.Sleep(50);
            }
        }
    }

    public void Dispose() => Stop();
}
