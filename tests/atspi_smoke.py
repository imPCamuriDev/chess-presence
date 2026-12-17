"""Inspect an actual Chromium accessibility tree without contacting Chess.com."""
import pathlib
import subprocess
import sys
import tempfile
import time

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / 'linux'))
import watch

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
        for _ in range(25):
            time.sleep(1)
            for frame in watch.frames():
                if frame in existing or 'Chess.com' not in frame.get_name():
                    continue
                for doc in watch.walk(frame, watch.Atspi.Role.DOCUMENT_WEB):
                    url = watch.document_url(doc)
                    links = watch.read_links(doc)
                    if len(links)==2 and links[0][0]=='Avatar de TestUser':
                        from unittest.mock import patch
                        with patch.object(watch, 'document_url', return_value=''):
                            assert watch.snapshot(doc, frame.get_name())[0] == 'https://www.chess.com/game/42'
                        with patch.object(watch, 'document_url', return_value='https://www.chess.com/game/42'):
                            assert watch.snapshot(doc, frame.get_name())[1] == links
                        with patch.object(watch, 'document_url', return_value='https://example.org'):
                            assert watch.snapshot(doc, frame.get_name()) is None
                        print("Document attribute available:", bool(url))
                        print("AT-SPI OK")
                        sys.exit(0)
        print([a.get_name() for a in watch.children(watch.desktop)])
        raise RuntimeError("AT-SPI did not expose expected links")
    finally:
        browser.terminate()
        browser.wait(timeout=10)
