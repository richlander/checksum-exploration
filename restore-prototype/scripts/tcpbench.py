import socket, sys, threading, time
mode = sys.argv[1]
if mode == "serve":            # serve PORT: send zeros to each client until it closes
    s = socket.socket(); s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    s.bind(("0.0.0.0", int(sys.argv[2]))); s.listen(64); s.settimeout(60)
    buf = bytes(1 << 20)
    def pump(c):
        try:
            while True: c.sendall(buf)
        except OSError: pass
    try:
        while True:
            c, _ = s.accept(); threading.Thread(target=pump, args=(c,), daemon=True).start()
    except socket.timeout: pass
else:                           # get HOST PORT STREAMS SECS
    host, port, n, secs = sys.argv[2], int(sys.argv[3]), int(sys.argv[4]), float(sys.argv[5])
    total = [0] * n
    def get(i):
        c = socket.create_connection((host, port)); end = time.time() + secs
        while time.time() < end: total[i] += len(c.recv(1 << 20))
        c.close()
    t = [threading.Thread(target=get, args=(i,)) for i in range(n)]; t0 = time.time()
    [x.start() for x in t]; [x.join() for x in t]
    print(f"streams={n} Gbit/s={sum(total)*8/(time.time()-t0)/1e9:.2f}")
