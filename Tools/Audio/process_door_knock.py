"""Build the distant, closed-door knock. Requires ffmpeg and numpy."""
from pathlib import Path
import subprocess
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
source = ROOT / "Tools/Audio/door-knock-source.mp3"
output = ROOT / "Assets/Resources/RoomAudio/DoorKnock.wav"
# The wooden door absorbs treble. Short, progressively darker reflections
# suggest a small furnished room rather than a long corridor or cavern.
filters = (
    "aformat=channel_layouts=mono,highpass=f=85,lowpass=f=1450:p=2,"
    "bass=g=2:f=190:w=0.7,"
    "aecho=0.85:1:27|43|71|109|163:0.18|0.14|0.10|0.065|0.035,"
    "lowpass=f=1800:p=2,afade=t=out:st=1.19:d=0.12"
)
raw = subprocess.check_output([
    "ffmpeg", "-v", "error", "-i", str(source), "-af", filters,
    "-ar", "44100", "-ac", "1", "-f", "f32le", "-",
])
samples = np.frombuffer(raw, dtype="<f4")
peak = float(np.max(np.abs(samples)))
gain = (10 ** (-6 / 20)) / max(peak, 1e-9)
subprocess.run([
    "ffmpeg", "-y", "-v", "error", "-f", "f32le", "-ar", "44100",
    "-ac", "1", "-i", "-", "-af", f"volume={gain:.9f}",
    "-c:a", "pcm_s16le", str(output),
], input=raw, check=True)
print(f"Created {output.name}: {len(samples)/44100:.2f}s, peak -6 dBFS")
