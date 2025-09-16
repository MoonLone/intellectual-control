using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PoseFrame
{
public string name;
public int count;
public int image_w;
public int image_h;
public long timestamp_ms;
public int version;
public List<float> points;
}

public class PoseUdpReceiver : MonoBehaviour
{
[Header("UDP")]
public int listenPort = 5005;

[Header("Scale/Offsets")]
public float depthScale = 1.5f;
public float xyScale = 1.5f;
public Vector3 rootOffset = Vector3.zero;

[Header("Bones (optional)")]
public Transform hips;
public Transform spine;
public Transform leftUpperArm;
public Transform leftLowerArm;
public Transform rightUpperArm;
public Transform rightLowerArm;
public Transform leftUpperLeg;
public Transform leftLowerLeg;
public Transform rightUpperLeg;
public Transform rightLowerLeg;

volatile PoseFrame latestFrame;
UdpClient client;
Thread recvThread;
readonly object frameLock = new object();

const int IDX_LEFT_SHOULDER = 11;
const int IDX_RIGHT_SHOULDER = 12;
const int IDX_LEFT_ELBOW = 13;
const int IDX_RIGHT_ELBOW = 14;
const int IDX_LEFT_WRIST = 15;
const int IDX_RIGHT_WRIST = 16;
const int IDX_LEFT_HIP = 23;
const int IDX_RIGHT_HIP = 24;
const int IDX_LEFT_KNEE = 25;
const int IDX_RIGHT_KNEE = 26;
const int IDX_LEFT_ANKLE = 27;
const int IDX_RIGHT_ANKLE = 28;

void Start()
{
Application.runInBackground = true;
client = new UdpClient(listenPort);
recvThread = new Thread(ReceiveLoop) { IsBackground = true };
recvThread.Start();
}

void OnDestroy()
{
try { client?.Close(); } catch {}
try { recvThread?.Abort(); } catch {}
}

void ReceiveLoop()
{
IPEndPoint any = new IPEndPoint(IPAddress.Any, listenPort);
while (true)
{
try
{
byte[] data = client.Receive(ref any);
string json = Encoding.UTF8.GetString(data);
PoseFrame frame = JsonUtility.FromJson<PoseFrame>(json);
lock (frameLock) { latestFrame = frame; }
}
catch (Exception) { }
}
}

void Update()
{
PoseFrame frame = null;
lock (frameLock) { frame = latestFrame; }
if (frame == null || frame.points == null || frame.points.Count < frame.count * 4) return;

Vector3[] pts = new Vector3[frame.count];
for (int i = 0; i < frame.count; i++)
{
float x = frame.points[i * 4 + 0];
float y = frame.points[i * 4 + 1];
float z = frame.points[i * 4 + 2];

float ux = (x - 0.5f) * 2f * xyScale;
float uy = (0.5f - y) * 2f * xyScale;
float uz = -z * depthScale;

pts[i] = new Vector3(ux, uy, uz);
}

Vector3 hipCenter = (pts[IDX_LEFT_HIP] + pts[IDX_RIGHT_HIP]) * 0.5f + rootOffset;
if (hips != null)
{
hips.position = Vector3.Lerp(hips.position, hipCenter, 0.5f);
}

ApplyBoneAim(pts, IDX_LEFT_SHOULDER, IDX_LEFT_ELBOW, leftUpperArm);
ApplyBoneAim(pts, IDX_LEFT_ELBOW, IDX_LEFT_WRIST, leftLowerArm);
ApplyBoneAim(pts, IDX_RIGHT_SHOULDER, IDX_RIGHT_ELBOW, rightUpperArm);
ApplyBoneAim(pts, IDX_RIGHT_ELBOW, IDX_RIGHT_WRIST, rightLowerArm);

ApplyBoneAim(pts, IDX_LEFT_HIP, IDX_LEFT_KNEE, leftUpperLeg);
ApplyBoneAim(pts, IDX_LEFT_KNEE, IDX_LEFT_ANKLE, leftLowerLeg);
ApplyBoneAim(pts, IDX_RIGHT_HIP, IDX_RIGHT_KNEE, rightUpperLeg);
ApplyBoneAim(pts, IDX_RIGHT_KNEE, IDX_RIGHT_ANKLE, rightLowerLeg);

if (spine != null)
{
Vector3 shoulderCenter = (pts[IDX_LEFT_SHOULDER] + pts[IDX_RIGHT_SHOULDER]) * 0.5f;
Vector3 upDir = (shoulderCenter - hipCenter).normalized;
Quaternion target = Quaternion.FromToRotation(spine.transform.up, upDir) * spine.rotation;
spine.rotation = Quaternion.Slerp(spine.rotation, target, 0.5f);
}
}

void ApplyBoneAim(Vector3[] pts, int idxA, int idxB, Transform bone)
{
if (bone == null) return;
Vector3 a = pts[idxA];
Vector3 b = pts[idxB];
Vector3 dir = (b - a);
if (dir.sqrMagnitude < 1e-6f) return;

Quaternion fromTo = Quaternion.FromToRotation(bone.rotation * Vector3.up, dir.normalized);
Quaternion target = fromTo * bone.rotation;

bone.rotation = Quaternion.Slerp(bone.rotation, target, 0.5f);
}
}
