
import json
import os
import urllib.request

USERNAME = "AhmedElAswani"
README = "README.md"

START = "<!-- LATEST_PROJECT:START -->"
END = "<!-- LATEST_PROJECT:END -->"

url = (
    f"https://api.github.com/users/{USERNAME}/repos"
    "?sort=pushed&direction=desc&per_page=100&type=owner"
)

request = urllib.request.Request(
    url,
    headers={
        "Accept": "application/vnd.github+json",
        "Authorization": f"Bearer {os.environ['GH_TOKEN']}",
        "X-GitHub-Api-Version": "2022-11-28",
    },
)

with urllib.request.urlopen(request) as response:
    repos = json.loads(response.read())

repos = [
    repo for repo in repos
    if not repo["fork"]
    and not repo["private"]
    and not repo["archived"]
    and repo["name"].lower() != USERNAME.lower()
]

if repos:
    repo = repos[0]
    name = repo["name"]
    description = (repo.get("description") or "A project I'm working on.").replace("|", "\\|")
    language = repo.get("language") or "Not specified"
    link = repo["html_url"]

    content = f"""### 🚀 {name}

{description}

**Primary Language:** `{language}`

[View Project]({link})

<sub>Last pushed: {repo["pushed_at"][:10]}</sub>
"""
else:
    content = """### 🚀 No Projects Published Yet

I'm currently working on new projects.
Stay tuned for upcoming updates! 💻
"""

with open(README, "r", encoding="utf-8") as file:
    readme = file.read()

# Create the markers automatically if they don't exist
if START not in readme or END not in readme:
    readme = readme.rstrip() + "\n\n" + START + "\n" + END + "\n"

before, remaining = readme.split(START, 1)
_, after = remaining.split(END, 1)

updated = before + START + "\n" + content + END + after

with open(README, "w", encoding="utf-8") as file:
    file.write(updated)

print("Latest project section updated successfully!")
