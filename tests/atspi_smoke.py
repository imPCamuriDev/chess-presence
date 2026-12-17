"""Inspect an actual Chromium accessibility tree without contacting Chess.com."""
import pathlib
import subprocess
import sys
import tempfile
import time

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / 'linux'))
import watch
print("AT-SPI API", [x for x in dir(watch.Atspi.Document) if "attr" in x])

with tempfile.TemporaryDirectory() as folder:
    page = pathlib.Path(folder) / "test.html"
    page.write_text("""<title>Test Chess.com</title>
      <a href="https://www.chess.com/member/TestUser">Avatar de TestUser</a>
      <a href="https://www.chess.com/analysis/game/live/42">Review</a>""")
    uri = page.as_uri()
    existing = set(watch.frames())
    browser = subprocess.Popen(["google-chrome", "--force-renderer-accessibility",
                                "--no-first-run", "--no-default-browser-check",
                                "--user-data-dir="+folder+"/profile","--app="+uri])
    try:
        time.sleep(2)
        print("Applications", [(app.get_name(),[(f.get_name(),f.get_role_name()) for f in watch.children(app)]) for app in watch.children(watch.desktop)])
        for _ in range(25):
            time.sleep(1)
            for frame in watch.frames():
                if frame in existing or 'Chess.com' not in frame.get_name():
                    continue
                for doc in watch.walk(frame, watch.Atspi.Role.DOCUMENT_WEB):
                    url = watch.document_url(doc)
                    links = watch.read_links(doc)
                    print("Found", url, links)
                    if url == uri and len(links)==2 and links[0][0]=='Avatar de TestUser':
                        print("AT-SPI OK")
                        sys.exit(0)
        print([a.get_name() for a in watch.children(watch.desktop)])
        raise RuntimeError("AT-SPI did not expose expected links")
    finally:
        browser.terminate()
        browser.wait(timeout=10)
