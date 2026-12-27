# Serves the trial build only while the check runs, only to this computer: python hserve.py <kind>
import http.server,threading,functools,subprocess,sys
class Q(http.server.SimpleHTTPRequestHandler):
    def log_message(s,*a): pass
s=http.server.ThreadingHTTPServer(("127.0.0.1",0),functools.partial(Q,directory=sys.argv[1])); threading.Thread(target=s.serve_forever,daemon=True).start()
u=f"http://localhost:{s.server_port}/"
ps=[subprocess.Popen([sys.executable,"-u","publiccheck2.py",u,n]) for n in sys.argv[2:]]
for p in ps: p.wait(560)
