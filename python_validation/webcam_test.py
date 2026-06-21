"""SkinScope - 웹캠 실시간 추론 테스트.

C# WinForms로 옮기기 전 파이프라인 검증용. 키 입력:
    q: 종료
    s: 현재 프레임 저장
    SPACE: 일시정지/재개
"""
from __future__ import annotations

import argparse
import time
from pathlib import Path

import cv2
from ultralytics import YOLO

from inference_test import draw_results, imwrite_unicode, load_disease_db


def run(model_path: str, cam_index: int, conf: float, imgsz: int,
        db_path: Path, capture_dir: Path) -> None:
    db = load_disease_db(db_path)
    print(f"[INFO] 모델 로드 중: {model_path}")
    model = YOLO(model_path)
    print(f"[INFO] 클래스: {model.names}")
    print("[INFO] 단축키: q=종료  s=저장  SPACE=일시정지")

    # CAP_DSHOW: 윈도우에서 카메라 초기화 시간을 줄이기 위한 백엔드 지정.
    cap = cv2.VideoCapture(cam_index, cv2.CAP_DSHOW)
    if not cap.isOpened():
        raise RuntimeError(f"카메라를 열 수 없습니다 (index={cam_index})")
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, 1280)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 720)

    capture_dir.mkdir(parents=True, exist_ok=True)
    fps_anchor = time.perf_counter()
    fps_text = "FPS: -"
    frame_count = 0
    last_annotated = None
    paused = False

    try:
        while True:
            if not paused:
                ok, frame = cap.read()
                if not ok:
                    print("[WARN] 프레임 수신 실패")
                    break

                t0 = time.perf_counter()
                results = model.predict(frame, conf=conf, imgsz=imgsz, verbose=False)
                infer_ms = (time.perf_counter() - t0) * 1000

                annotated, detections = draw_results(frame, results[0], db)
                last_annotated = annotated

                frame_count += 1
                if frame_count >= 10:
                    now = time.perf_counter()
                    fps_text = f"FPS: {frame_count / (now - fps_anchor):.1f}"
                    fps_anchor = now
                    frame_count = 0

                hud = f"{fps_text}  infer:{infer_ms:.0f}ms  det:{len(detections)}"
                cv2.putText(annotated, hud, (10, 28),
                            cv2.FONT_HERSHEY_SIMPLEX, 0.7, (50, 230, 50), 2)

            cv2.imshow("SkinScope - Webcam Test", last_annotated if last_annotated is not None else frame)

            key = cv2.waitKey(1) & 0xFF
            if key == ord("q"):
                break
            if key == ord("s") and last_annotated is not None:
                ts = time.strftime("%Y%m%d_%H%M%S")
                out = capture_dir / f"capture_{ts}.jpg"
                imwrite_unicode(out, last_annotated)
                print(f"[OK] 저장: {out}")
            if key == ord(" "):
                paused = not paused
                print(f"[INFO] {'일시정지' if paused else '재개'}")
    finally:
        cap.release()
        cv2.destroyAllWindows()


def parse_args() -> argparse.Namespace:
    p = argparse.ArgumentParser(description="SkinScope - 웹캠 실시간 추론 테스트")
    p.add_argument("--model", required=True, help=".pt 또는 .onnx 모델 경로")
    p.add_argument("--cam", type=int, default=0, help="카메라 인덱스")
    p.add_argument("--conf", type=float, default=0.25)
    p.add_argument("--imgsz", type=int, default=640)
    p.add_argument("--db", default="../disease_db.txt")
    p.add_argument("--capture-dir", default="captures")
    return p.parse_args()


if __name__ == "__main__":
    args = parse_args()
    run(args.model, args.cam, args.conf, args.imgsz,
        Path(args.db), Path(args.capture_dir))
