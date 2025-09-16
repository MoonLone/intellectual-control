Mediapipe to Unity Pose Streaming (Python + UDP)

This sample streams 33 MediaPipe Pose landmarks from Python to Unity over UDP to drive a rig in real time.

Structure:
- python/pose_sender.py
- python/requirements.txt
- unity/Assets/Scripts/PoseUdpReceiver.cs

Prerequisites:
- Windows 10/11, Python 3.8+ (64-bit), Unity 2021.3+, Webcam

Python sender setup (PowerShell):
1) py -m venv .venv
2) .\.venv\Scripts\pip install -U pip
3) .\.venv\Scripts\pip install -r python\requirements.txt
4) .\.venv\Scripts\python python\pose_sender.py

Unity steps:
1) Create a 3D project and open it.
2) Copy unity\Assets\Scripts\PoseUdpReceiver.cs into Assets\Scripts.
3) Create scene PoseDemo.
4) Create Empty PoseReceiver and add PoseUdpReceiver component.
5) Set Listen Port to 5005.
6) Create a simple rig of empties and assign bones.
7) Press Play, then run Python sender.

Tuning:
- Adjust xyScale/depthScale/rootOffset in component.

Troubleshooting:
- Firewall/port, rotations axis, jitter smoothing.

License: MIT
