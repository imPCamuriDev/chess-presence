"""Read public Chess.com links in one newly opened browser frame via AT-SPI."""
import json
import re
import sys
import time

import gi
gi.require_version("Atspi", "2.0")
from gi.repository import Atspi, GLib

Atspi.init()
Atspi.set_timeout(1200, 3000)
desktop = Atspi.get_desktop(0)
errors = (GLib.Error, RuntimeError, TypeError, AttributeError)
site = re.compile(r"https://(?:www\.)?chess\.com/(?:[a-z]{2}/)?")
game = re.compile(site.pattern + r"game/(?:live/)?[0-9]+/?(?:[?#].*)?$")
link = re.compile(site.pattern + r"(?:member/|analysis/game/)")


def children(node):
    for i in range(min(500, node.get_child_count())):
        child = node.get_child_at_index(i)
        if child:
            yield child


def frames():
    # Process desktop child additions and removals before reading AT-SPI's cache.
    context = GLib.MainContext.default()
    for _ in range(200):
        if not context.iteration(False):
            break
    desktop.clear_cache()
    for app in children(desktop):
        try:
            if not re.search("chrome|chromium|brave|edge|firefox", app.get_name(), re.I):
                continue
            for frame in children(app):
                if frame.get_role() in (Atspi.Role.FRAME, Atspi.Role.WINDOW):
                    yield frame
        except errors:
            continue


def walk(root, target):
    stack = [root]
    for _ in range(1800):
        if not stack:
            break
        node = stack.pop()
        role = node.get_role()
        if role == target:
            yield node
        elif node == root or role not in (Atspi.Role.DOCUMENT_WEB, Atspi.Role.ENTRY,
                                          Atspi.Role.PASSWORD_TEXT):
            stack.extend(reversed(list(children(node))))


def document_url(doc):
    for key in ("DocURL", "doc-url", "url", "URI"):
        value = Atspi.Document.get_document_attribute_value(doc, key)
        if value:
            return value
    return ""


def snapshot(doc, title):
    url = document_url(doc)
    if game.fullmatch(url):
        return [url, read_links(doc)]
    # Chromium may expose hyperlink URIs but omit the document URL.
    # Only accept a single explicit completed-game review in that case.
    if not url and "chess.com" in title.lower():
        links = read_links(doc)
        ids = {match[1] for _, href in links if (match := re.fullmatch(
            site.pattern + r"analysis/game/(?:live/)?([0-9]+)/?(?:[?#].*)?", href))}
        if len(ids) == 1:
            return ["https://www.chess.com/game/" + ids.pop(), links]
    return "lobby" if site.match(url) else None


def read_links(doc):
    result = []
    for node in walk(doc, Atspi.Role.LINK):
        try:
            href = node.get_hyperlink().get_uri(0)
            if href and link.match(href):
                result.append([node.get_name()[:150], href[:350]])
        except errors:
            continue
    return result


def main():
    existing = set(frames())
    print("ready", flush=True)
    frame = None
    while True:
        time.sleep(2)
        try:
            if frame is None:
                candidates = [f for f in frames() if f not in existing and
                              "chess.com" in f.get_name().lower()]
                if len(candidates) == 1:
                    frame = candidates[0]
                continue
            if frame.get_state_set().contains(Atspi.StateType.DEFUNCT):
                return
            for doc in walk(frame, Atspi.Role.DOCUMENT_WEB):
                data = snapshot(doc, frame.get_name())
                if data:
                    print("lobby" if data == "lobby" else json.dumps(data), flush=True)
                    break
        except errors:
            continue


if __name__ == "__main__":
    main()
