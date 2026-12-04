set -eu
file=$(mktemp)
trap 'rm -f "$file"' EXIT
python3 -c 'import math,struct,sys,wave
with wave.open(sys.argv[1], "wb") as w:
 w.setparams((1,2,24000,0,"NONE",""))
 w.writeframes(b"".join(struct.pack("<h",int(2200*math.sin(2*math.pi*440*n/24000))) for n in range(12000)))' "$file"
paplay "$file"
printf 'PulseAudio completed the 0.5 second playback request. Confirm the tone at the Windows output device.\n'
