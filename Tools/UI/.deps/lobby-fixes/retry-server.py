from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from io import BytesIO
import wave, math, struct, time
b=BytesIO()
with wave.open(b, 'wb') as w:
 w.setnchannels(1);w.setsampwidth(2);w.setframerate(22050)
 w.writeframes(b''.join(struct.pack('<h',int(250*math.sin(i*2*math.pi*220/22050))) for i in range(22050*15)))
audio=b.getvalue()
class H(BaseHTTPRequestHandler):
 attempts=0
 def do_GET(self):
  if self.path == "/retry.wav":
   H.attempts+=1
   if H.attempts == 1:
    self.send_response(503);self.end_headers();return
  time.sleep(1)
  self.send_response(200);self.send_header('Content-Type','audio/wav');self.send_header('Content-Length',str(len(audio)));self.end_headers();self.wfile.write(audio)
 def log_message(self,*a): pass
ThreadingHTTPServer(('127.0.0.1',8438),H).serve_forever()
