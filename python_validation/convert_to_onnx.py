"""SkinScope - YOLO .pt -> ONNX 변환 스크립트 (C# OnnxRuntime 이식용).

사용 예:
    python convert_to_onnx.py --model best.pt
    python convert_to_onnx.py --model best.pt --imgsz 640 --opset 12

C# 측에서 입력 텐서 shape는 [1, 3, imgsz, imgsz] (NCHW, float32, 0~1) 입니다.
"""
from __future__ import annotations

import argparse
from pathlib import Path

from ultralytics import YOLO


def convert(pt_path: str, imgsz: int, opset: int, simplify: bool, half: bool) -> Path:
    src = Path(pt_path)
    if not src.exists():
        raise FileNotFoundError(f"모델 파일 없음: {pt_path}")

    print(f"[INFO] 모델 로드: {src}")
    model = YOLO(str(src))

    print(f"[INFO] ONNX 변환 시작 (imgsz={imgsz}, opset={opset}, simplify={simplify}, half={half})")
    onnx_path = model.export(
        format="onnx",
        imgsz=imgsz,
        opset=opset,
        simplify=simplify,
        dynamic=False,
        half=half,
    )

    out = Path(onnx_path)
    print(f"[OK] 변환 완료: {out}")
    print(f"[INFO] 파일 크기: {out.stat().st_size / (1024 * 1024):.2f} MB")

    print("\n=== C# 이식 가이드 ===")
    print(f"  - 입력 shape : [1, 3, {imgsz}, {imgsz}] (NCHW, float32)")
    print("  - 정규화      : pixel / 255.0")
    print("  - 채널 순서   : RGB (OpenCvSharp는 기본 BGR이므로 변환 필요)")
    print(f"  - 클래스 이름 : {model.names}")
    return out


def parse_args() -> argparse.Namespace:
    p = argparse.ArgumentParser(description="YOLO .pt → ONNX 변환 (C# 이식 준비)")
    p.add_argument("--model", required=True, help=".pt 가중치 경로")
    p.add_argument("--imgsz", type=int, default=640, help="입력 해상도 (정사각)")
    p.add_argument("--opset", type=int, default=12, help="ONNX opset 버전")
    p.add_argument("--no-simplify", action="store_true", help="onnxsim 단순화 생략")
    p.add_argument("--half", action="store_true", help="FP16 변환 (GPU 추론용)")
    return p.parse_args()


if __name__ == "__main__":
    args = parse_args()
    convert(args.model, args.imgsz, args.opset,
            simplify=not args.no_simplify, half=args.half)
