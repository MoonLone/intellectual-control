import socket
import json
import cv2
import mediapipe as mp
import time
import sys

UDP_IP = "127.0.0.1"   # Unity 端 IP（同机为 127.0.0.1）
UDP_PORT = 5005        # Unity 端口
TARGET_FPS = 30        # 目标发送帧率
MIN_VISIBILITY = 0.2   # 可见性阈值（低于此值可选择跳过该点）

def main():
    # 创建 UDP 套接字（非阻塞，避免偶发阻塞）
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.setblocking(False)

    # 初始化摄像头
    cap = cv2.VideoCapture(0, cv2.CAP_DSHOW)
    cap.set(cv2.CAP_PROP_FRAME_WIDTH, 1280)
    cap.set(cv2.CAP_PROP_FRAME_HEIGHT, 720)
    if not cap.isOpened():
        print("Error: Cannot open camera.", file=sys.stderr)
        return

    # 创建窗口（避免被系统恢复导致的反复弹窗）
    cv2.namedWindow("Pose Sender", cv2.WINDOW_NORMAL)

    mp_drawing = mp.solutions.drawing_utils
    mp_pose = mp.solutions.pose

    # 用 monotonic 控制发送频率
    send_interval = 1.0 / max(1, TARGET_FPS)
    last_send_ts = 0.0

    def pack_frame(landmarks, image_w, image_h):
        # landmarks: 33 个点，每点(x,y,z,visibility)
        points = []
        for lm in landmarks:
            points.extend([lm.x, lm.y, lm.z, lm.visibility])
        payload = {
            "name": "pose",
            "count": len(landmarks),
            "image_w": image_w,
            "image_h": image_h,
            "points": points,
            "timestamp_ms": int(time.time() * 1000),
            "version": 1
        }
        return json.dumps(payload).encode("utf-8")

    try:
        with mp_pose.Pose(
            static_image_mode=False,
            model_complexity=1,
            enable_segmentation=False,
            smooth_landmarks=True,
            min_detection_confidence=0.6,
            min_tracking_confidence=0.6
        ) as pose:
            fail_count = 0
            max_fail = 5  # 连续失败上限，超过则退出

            while True:
                # 如果窗口被手动关闭，退出
                if cv2.getWindowProperty("Pose Sender", cv2.WND_PROP_VISIBLE) < 1:
                    break

                ok, frame = cap.read()
                if not ok:
                    fail_count += 1
                    time.sleep(0.05)  # 小憩避免高占用
                    if fail_count >= max_fail:
                        print("Camera read failed repeatedly. Exiting.", file=sys.stderr)
                        break
                    # 继续读下一帧，但仍处理窗口消息
                    if cv2.waitKey(1) & 0xFF in (27, ord('q')):
                        break
                    continue
                else:
                    fail_count = 0

                # MediaPipe 使用 RGB
                frame_rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
                result = pose.process(frame_rgb)

                # 可视化（调试）
                if result.pose_landmarks:
                    mp_drawing.draw_landmarks(
                        frame,
                        result.pose_landmarks,
                        mp_pose.POSE_CONNECTIONS,
                        landmark_drawing_spec=mp_drawing.DrawingSpec(color=(0, 255, 0), thickness=2, circle_radius=2),
                        connection_drawing_spec=mp_drawing.DrawingSpec(color=(0, 255, 255), thickness=2)
                    )

                # 发送频率控制
                now = time.monotonic()
                if result.pose_landmarks and (now - last_send_ts) >= send_interval:
                    h, w = frame.shape[:2]
                    try:
                        data = pack_frame(result.pose_landmarks.landmark, w, h)
                        sock.sendto(data, (UDP_IP, UDP_PORT))
                        last_send_ts = now
                    except (BlockingIOError, OSError) as e:
                        # 非致命发送问题：跳过该帧
                        print(f"Send warning: {e}", file=sys.stderr)

                # 显示窗口，ESC 或 q 退出
                cv2.imshow("Pose Sender", frame)
                key = cv2.waitKey(1) & 0xFF
                if key == 27 or key == ord('q'):
                    break

    except KeyboardInterrupt:
        print("Interrupted by user.")
    except Exception as e:
        print(f"Fatal error: {e}", file=sys.stderr)
    finally:
        # 资源清理，确保优雅退出
        try:
            cap.release()
        except Exception:
            pass
        try:
            cv2.destroyAllWindows()
            cv2.waitKey(1)  # 触发窗口消息循环，确保销毁
        except Exception:
            pass
        try:
            sock.close()
        except Exception:
            pass

if __name__ == "__main__":
    main()