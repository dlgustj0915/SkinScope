using System.Runtime.InteropServices;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using SkinScope.Models;

namespace SkinScope.Services;

/// <summary>
/// best.onnx (YOLOv8 detect, 640x640, 8 classes) 추론 래퍼.
/// 더미 대신 실제 모델로 검출하여 이미지마다 다른 결과가 나오도록 한다.
/// </summary>
public sealed class SkinDetector : IDisposable
{
    // 모델 메타데이터(names)에서 추출한 클래스 순서. DB 키는 소문자 매칭됨.
    private static readonly string[] ClassNames =
    {
        "Acne", "Chicken Skin", "Eczema", "Healthy Skin",
        "Leprosy", "Psoriasis", "Ringworm", "Warts",
    };

    private const int InputSize = 640;

    private readonly InferenceSession _session;
    private readonly string _inputName;

    public float ConfThreshold { get; set; } = 0.25f;
    public float IouThreshold { get; set; } = 0.45f;

    public SkinDetector(string modelPath)
    {
        if (!File.Exists(modelPath))
            throw new FileNotFoundException($"ONNX 모델을 찾을 수 없습니다: {modelPath}");

        _session = new InferenceSession(modelPath);
        _inputName = _session.InputMetadata.Keys.First();
    }

    /// <summary>
    /// 입력 이미지를 추론하여 신뢰도 내림차순 검출 목록을 반환한다(원본 좌표계, Info 미포함).
    /// </summary>
    public IReadOnlyList<Detection> Detect(Bitmap bitmap)
    {
        using var src = ToBgrMat(bitmap);
        int ow = src.Width, oh = src.Height;

        // 종횡비 유지 레터박스(640x640, 패딩 114).
        float scale = Math.Min((float)InputSize / ow, (float)InputSize / oh);
        int nw = (int)Math.Round(ow * scale);
        int nh = (int)Math.Round(oh * scale);
        int padX = (InputSize - nw) / 2;
        int padY = (InputSize - nh) / 2;

        using var resized = new Mat();
        Cv2.Resize(src, resized, new OpenCvSharp.Size(nw, nh));
        using var canvas = new Mat(InputSize, InputSize, MatType.CV_8UC3, new Scalar(114, 114, 114));
        resized.CopyTo(new Mat(canvas, new Rect(padX, padY, nw, nh)));

        var input = BuildTensor(canvas);

        using var results = _session.Run(
            new[] { NamedOnnxValue.CreateFromTensor(_inputName, input) });
        var output = results.First().AsTensor<float>();

        return Decode(output, scale, padX, padY, ow, oh);
    }

    private static Mat ToBgrMat(Bitmap bitmap)
    {
        var mat = BitmapConverter.ToMat(bitmap);
        if (mat.Channels() == 4)
        {
            var bgr = new Mat();
            Cv2.CvtColor(mat, bgr, ColorConversionCodes.BGRA2BGR);
            mat.Dispose();
            return bgr;
        }
        if (mat.Channels() == 1)
        {
            var bgr = new Mat();
            Cv2.CvtColor(mat, bgr, ColorConversionCodes.GRAY2BGR);
            mat.Dispose();
            return bgr;
        }
        return mat;
    }

    private static DenseTensor<float> BuildTensor(Mat canvasBgr)
    {
        int n = InputSize * InputSize;
        var buf = new byte[n * 3];
        Marshal.Copy(canvasBgr.Data, buf, 0, buf.Length); // 연속 메모리 보장된 신규 Mat

        var tensor = new DenseTensor<float>(new[] { 1, 3, InputSize, InputSize });
        var dst = tensor.Buffer.Span;
        // BGR(byte, HWC) → RGB(float, CHW), 0~1 정규화
        for (int i = 0; i < n; i++)
        {
            byte b = buf[i * 3 + 0];
            byte g = buf[i * 3 + 1];
            byte r = buf[i * 3 + 2];
            dst[i] = r / 255f;             // R 채널
            dst[n + i] = g / 255f;         // G 채널
            dst[2 * n + i] = b / 255f;     // B 채널
        }
        return tensor;
    }

    private List<Detection> Decode(
        Tensor<float> output, float scale, int padX, int padY, int ow, int oh)
    {
        // YOLOv8 detect (nms=False) 출력. 표준 export는 채널 우선 [1, 4+nc, anchors]지만
        // 일부 export는 전치된 [1, anchors, 4+nc]라 더 작은 축을 채널(=4+nc)로 판별.
        int d1 = output.Dimensions[1];
        int d2 = output.Dimensions[2];
        bool channelsFirst = d1 <= d2;
        int channels = channelsFirst ? d1 : d2;
        int anchors = channelsFirst ? d2 : d1;
        int nc = channels - 4;
        var data = output.ToArray();

        // (채널 c, 앵커 a) 평탄 인덱스
        int At(int c, int a) => channelsFirst ? c * anchors + a : a * channels + c;

        var candidates = new List<(RectangleF box, float conf, int cls)>();
        for (int a = 0; a < anchors; a++)
        {
            // 최대 점수 클래스 탐색
            int bestCls = -1;
            float bestScore = 0f;
            for (int c = 0; c < nc; c++)
            {
                float s = data[At(4 + c, a)];
                if (s > bestScore) { bestScore = s; bestCls = c; }
            }
            if (bestScore < ConfThreshold || bestCls < 0) continue;

            float cx = data[At(0, a)];
            float cy = data[At(1, a)];
            float w = data[At(2, a)];
            float h = data[At(3, a)];

            // 레터박스 좌표 → 원본 좌표
            float x1 = (cx - w / 2 - padX) / scale;
            float y1 = (cy - h / 2 - padY) / scale;
            float x2 = (cx + w / 2 - padX) / scale;
            float y2 = (cy + h / 2 - padY) / scale;

            x1 = Math.Clamp(x1, 0, ow);
            y1 = Math.Clamp(y1, 0, oh);
            x2 = Math.Clamp(x2, 0, ow);
            y2 = Math.Clamp(y2, 0, oh);

            candidates.Add((RectangleF.FromLTRB(x1, y1, x2, y2), bestScore, bestCls));
        }

        var kept = NonMaxSuppression(candidates);
        return kept
            .OrderByDescending(d => d.conf)
            .Select(d => new Detection(
                ClassName: ClassNames[d.cls],
                Confidence: d.conf,
                X1: (int)d.box.Left,
                Y1: (int)d.box.Top,
                X2: (int)d.box.Right,
                Y2: (int)d.box.Bottom,
                Info: null))
            .ToList();
    }

    private List<(RectangleF box, float conf, int cls)> NonMaxSuppression(
        List<(RectangleF box, float conf, int cls)> items)
    {
        var ordered = items.OrderByDescending(i => i.conf).ToList();
        var kept = new List<(RectangleF box, float conf, int cls)>();
        while (ordered.Count > 0)
        {
            var top = ordered[0];
            kept.Add(top);
            ordered.RemoveAt(0);
            ordered.RemoveAll(o => o.cls == top.cls && Iou(top.box, o.box) > IouThreshold);
        }
        return kept;
    }

    private static float Iou(RectangleF a, RectangleF b)
    {
        float ix1 = Math.Max(a.Left, b.Left);
        float iy1 = Math.Max(a.Top, b.Top);
        float ix2 = Math.Min(a.Right, b.Right);
        float iy2 = Math.Min(a.Bottom, b.Bottom);
        float iw = Math.Max(0, ix2 - ix1);
        float ih = Math.Max(0, iy2 - iy1);
        float inter = iw * ih;
        float union = a.Width * a.Height + b.Width * b.Height - inter;
        return union <= 0 ? 0 : inter / union;
    }

    public void Dispose() => _session.Dispose();
}
