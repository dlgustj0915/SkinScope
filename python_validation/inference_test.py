"""SkinScope - YOLO 피부질환 검출 모델 검증 스크립트.

사용 예:
    python inference_test.py --model best.pt --source ../samples
    python inference_test.py --model best.pt --source ../samples/test.jpg --conf 0.3
"""
from __future__ import annotations

import argparse
import json
import time
from pathlib import Path

import cv2
import numpy as np
from ultralytics import YOLO


SEVERITY_COLOR_BGR = {
    "정상": (0, 200, 0),
    "경증": (0, 220, 220),
    "중등도": (0, 140, 255),
    "중증": (0, 0, 230),
}
DEFAULT_COLOR_BGR = (200, 200, 200)
IMG_EXTS = {".jpg", ".jpeg", ".png", ".bmp", ".webp"}


def imread_unicode(path: Path) -> np.ndarray | None:
    # cv2.imread는 Windows에서 한글 경로를 처리하지 못해 우회 구현.
    try:
        data = np.fromfile(str(path), dtype=np.uint8)
        return cv2.imdecode(data, cv2.IMREAD_COLOR)
    except Exception:
        return None


def imwrite_unicode(path: Path, img: np.ndarray) -> bool:
    ext = path.suffix if path.suffix else ".jpg"
    ok, buf = cv2.imencode(ext, img)
    if not ok:
        return False
    buf.tofile(str(path))
    return True


def load_disease_db(db_path: Path) -> dict:
    if not db_path.exists():
        print(f"[WARN] 질환 DB 없음: {db_path} (대응법 표시 생략)")
        return {}
    info: dict[str, dict[str, str]] = {}
    for raw in db_path.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#"):
            continue
        parts = [p.strip() for p in line.split("|")]
        if len(parts) < 4:
            continue
        name, severity, care, hospital = parts[:4]
        info[name.lower()] = {"severity": severity, "care": care, "hospital": hospital}
    return info


def draw_results(image: np.ndarray, result, db: dict) -> tuple[np.ndarray, list[dict]]:
    annotated = image.copy()
    detections: list[dict] = []
    if result.boxes is None or len(result.boxes) == 0:
        return annotated, detections

    names = result.names
    for box in result.boxes:
        x1, y1, x2, y2 = (int(v) for v in box.xyxy[0].tolist())
        cls_id = int(box.cls[0].item())
        conf = float(box.conf[0].item())
        cls_name = names.get(cls_id, str(cls_id)) if isinstance(names, dict) else names[cls_id]

        info = db.get(cls_name.lower(), {})
        severity = info.get("severity", "")
        color = SEVERITY_COLOR_BGR.get(severity, DEFAULT_COLOR_BGR)

        cv2.rectangle(annotated, (x1, y1), (x2, y2), color, 2)
        label = f"{cls_name} {conf:.2f}"
        if severity:
            label += f" [{severity}]"
        (tw, th), _ = cv2.getTextSize(label, cv2.FONT_HERSHEY_SIMPLEX, 0.6, 2)
        cv2.rectangle(annotated, (x1, max(0, y1 - th - 8)), (x1 + tw + 6, y1), color, -1)
        cv2.putText(annotated, label, (x1 + 3, y1 - 5),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.6, (255, 255, 255), 2)

        detections.append({
            "class": cls_name,
            "confidence": round(conf, 4),
            "bbox": [x1, y1, x2, y2],
            "severity": severity,
            "care": info.get("care", ""),
            "hospital": info.get("hospital", ""),
        })
    return annotated, detections


def collect_images(source: Path) -> list[Path]:
    if source.is_file():
        return [source] if source.suffix.lower() in IMG_EXTS else []
    if source.is_dir():
        return sorted(p for p in source.rglob("*") if p.suffix.lower() in IMG_EXTS)
    raise FileNotFoundError(f"입력 경로를 찾을 수 없음: {source}")


def run(model_path: str, source: str, conf: float, imgsz: int,
        save_dir: Path, db_path: Path) -> None:
    db = load_disease_db(db_path)

    print(f"[INFO] 모델 로드 중: {model_path}")
    model = YOLO(model_path)
    print(f"[INFO] 클래스 목록 ({len(model.names)}개): {model.names}")

    images = collect_images(Path(source))
    if not images:
        print(f"[ERROR] 처리할 이미지가 없습니다: {source}")
        return

    save_dir.mkdir(parents=True, exist_ok=True)
    summary: list[dict] = []
    total_ms = 0.0

    for idx, img_path in enumerate(images, 1):
        image = imread_unicode(img_path)
        if image is None:
            print(f"[WARN] 읽기 실패: {img_path}")
            continue

        t0 = time.perf_counter()
        results = model.predict(image, conf=conf, imgsz=imgsz, verbose=False)
        elapsed_ms = (time.perf_counter() - t0) * 1000
        total_ms += elapsed_ms

        annotated, detections = draw_results(image, results[0], db)
        out_path = save_dir / f"{img_path.stem}_pred.jpg"
        imwrite_unicode(out_path, annotated)

        print(f"\n[{idx}/{len(images)}] {img_path.name}  ({elapsed_ms:.1f} ms)")
        if not detections:
            print("    검출 없음")
        for d in detections:
            sev = f" [{d['severity']}]" if d['severity'] else ""
            print(f"    - {d['class']} conf={d['confidence']:.3f}{sev}")
            if d["care"]:
                print(f"      관리: {d['care']}")
            if d["hospital"]:
                print(f"      병원: {d['hospital']}")
        print(f"    저장 → {out_path}")

        summary.append({
            "image": str(img_path),
            "output": str(out_path),
            "inference_ms": round(elapsed_ms, 2),
            "detections": detections,
        })

    summary_path = save_dir / "summary.json"
    summary_path.write_text(
        json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8"
    )
    avg_ms = total_ms / max(1, len(summary))
    print(f"\n[OK] 총 {len(summary)}장 처리, 평균 {avg_ms:.1f} ms/장")
    print(f"[OK] 요약 저장: {summary_path}")


def parse_args() -> argparse.Namespace:
    p = argparse.ArgumentParser(description="SkinScope - YOLO 피부질환 모델 검증")
    p.add_argument("--model", required=True, help=".pt 또는 .onnx 모델 경로")
    p.add_argument("--source", required=True, help="이미지 파일 또는 폴더 경로")
    p.add_argument("--conf", type=float, default=0.25, help="신뢰도 임계값 (0~1)")
    p.add_argument("--imgsz", type=int, default=640, help="추론 입력 크기")
    p.add_argument("--save-dir", default="outputs", help="결과 저장 폴더")
    p.add_argument("--db", default="../disease_db.txt", help="질환 DB 경로")
    return p.parse_args()


if __name__ == "__main__":
    args = parse_args()
    run(args.model, args.source, args.conf, args.imgsz,
        Path(args.save_dir), Path(args.db))
