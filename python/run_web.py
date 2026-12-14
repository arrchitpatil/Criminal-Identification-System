#!/usr/bin/env python
"""Starts the web interface:  python python/run_web.py   ->  http://127.0.0.1:5050"""
import sys, webbrowser, threading

import config
from web.app import create_app

if __name__ == "__main__":
    cfg = config.load()
    host, port = cfg["web"]["host"], int(cfg["web"]["port"])
    app = create_app(cfg)
    url = f"http://{'127.0.0.1' if host in ('0.0.0.0', '') else host}:{port}"
    print(f"\n  Criminal Identification System running at {url}\n  (Ctrl+C to stop)\n")
    if "--no-browser" not in sys.argv:
        threading.Timer(1.2, lambda: webbrowser.open(url)).start()
    app.run(host=host, port=port, threaded=True, debug=False)
