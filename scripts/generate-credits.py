#!/usr/bin/env python3
"""Draws the credits image of the README.

Collaborators come from the README. Contributors are the repository's commit authors on GitHub, most commits first,
followed by the people only the README lists, whose work is not in the commit history under their account. README
names replace GitHub logins. Entries without a GitHub link are left out, because they have no avatar.

    python3 scripts/generate-credits.py <output.svg>

GITHUB_TOKEN is optional and only raises the API rate limit.
"""

import base64
import html
import json
import os
import re
import sys
import urllib.request
from pathlib import Path

REPOSITORY = "Mar7thDev/March7thHoney"
# Coding assistants with ordinary user accounts; accounts of type Bot are skipped by type.
ASSISTANTS = {"claude", "cursoragent"}
WIDTH, PER_ROW = 1280, 6


def fetch(url):
    headers = {"User-Agent": "March7thHoney-credits"}
    token = os.environ.get("GITHUB_TOKEN")
    if token and url.startswith("https://api.github.com/"):
        headers["Authorization"] = f"Bearer {token}"
    with urllib.request.urlopen(urllib.request.Request(url, headers=headers), timeout=30) as response:
        return response.read(), response.headers.get_content_type()


def readme_section(readme, title):
    match = re.search(rf"^### {title}\n(.*?)(?=^#|^<a )", readme, re.S | re.M)
    if not match:
        sys.exit(f"README.md has no '### {title}' section")
    return re.findall(r"^- \[([^\]]+)\]\(https://github\.com/([^/)]+)\)", match[1], re.M)


def commit_authors():
    authors, page = [], 1
    while True:
        batch = json.loads(fetch(f"https://api.github.com/repos/{REPOSITORY}/contributors?per_page=100&page={page}")[0])
        authors += [user["login"] for user in batch if user["type"] == "User"]
        if len(batch) < 100:
            return authors
        page += 1


def people():
    readme = (Path(__file__).resolve().parent.parent / "README.md").read_text(encoding="utf-8")
    collaborators = readme_section(readme, "Collaborators")
    listed = readme_section(readme, "Contributors")
    names = {login.lower(): name for name, login in listed}
    skip = ASSISTANTS | {login.lower() for _, login in collaborators}
    logins = {}
    for login in commit_authors() + [login for _, login in listed]:
        if login.lower() not in skip:
            logins.setdefault(login.lower(), login)
    return collaborators, [(names.get(key, login), login) for key, login in logins.items()]


def person(x, y, radius, name, login, font_size):
    data, mime = fetch(f"https://github.com/{login}.png?size=120")
    label = html.escape(name if len(name) <= 20 else name[:19] + "…")
    return f'''  <circle cx="{x}" cy="{y}" r="{radius + 3}" fill="url(#accent)"/>
  <image x="{x - radius}" y="{y - radius}" width="{2 * radius}" height="{2 * radius}" clip-path="url(#round)" href="data:{mime};base64,{base64.b64encode(data).decode()}"/>
  <text x="{x}" y="{y + radius + 34}" text-anchor="middle" font-size="{font_size}" font-weight="600" fill="#f3f1ff">{label}</text>'''


def heading(y, text):
    return (f'  <text x="{WIDTH // 2}" y="{y}" text-anchor="middle" font-size="22" font-weight="700" '
            f'letter-spacing="3" fill="#b9b4dc">{text}</text>')


def grid(entries, top, radius, column, row, font_size):
    parts = []
    for index, (name, login) in enumerate(entries):
        line = index // PER_ROW
        in_line = min(PER_ROW, len(entries) - line * PER_ROW)
        x = round(WIDTH / 2 + (index % PER_ROW - (in_line - 1) / 2) * column)
        parts.append(person(x, top + line * row, radius, name, login, font_size))
    return parts, top + (len(entries) - 1) // PER_ROW * row


def draw(collaborators, contributors):
    upper, bottom = grid(collaborators, 146, 52, 200, 180, 22)
    lower, end = grid(contributors, bottom + 220, 42, 200, 150, 18)
    height = end + 106
    body = "\n".join([heading(62, "COLLABORATORS"), *upper, heading(bottom + 146, "CONTRIBUTORS"), *lower])
    label = html.escape("Credits: " + ", ".join(name for name, _ in collaborators + contributors), quote=True)
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {WIDTH} {height}" width="{WIDTH}" height="{height}" role="img" aria-label="{label}" font-family="'Segoe UI', 'Helvetica Neue', Arial, sans-serif">
  <defs>
    <linearGradient id="bg" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#0b1020"/>
      <stop offset="0.55" stop-color="#141033"/>
      <stop offset="1" stop-color="#1d1238"/>
    </linearGradient>
    <linearGradient id="accent" x1="0" y1="0" x2="1" y2="1">
      <stop offset="0" stop-color="#ff8fb1"/>
      <stop offset="1" stop-color="#7fd8ff"/>
    </linearGradient>
    <clipPath id="round" clipPathUnits="objectBoundingBox"><circle cx="0.5" cy="0.5" r="0.5"/></clipPath>
  </defs>
  <rect width="{WIDTH}" height="{height}" rx="24" fill="url(#bg)"/>
{body}
</svg>
'''


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    Path(sys.argv[1]).write_text(draw(*people()), encoding="utf-8", newline="\n")
