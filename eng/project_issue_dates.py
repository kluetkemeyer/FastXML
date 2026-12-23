"""Fill empty GitHub Project date fields when a repository issue advances."""

import json
import os
import time
from datetime import datetime
from urllib.request import Request, urlopen
from zoneinfo import ZoneInfo


PROJECT_QUERY = """
query($owner: String!, $number: Int!) {
  user(login: $owner) {
    projectV2(number: $number) {
      id
      start: field(name: "Start date") { ... on ProjectV2Field { id dataType } }
      target: field(name: "Target date") { ... on ProjectV2Field { id dataType } }
    }
  }
}
"""

ITEM_QUERY = """
query($issue: ID!, $cursor: String) {
  node(id: $issue) {
    ... on Issue {
      projectItems(first: 100, after: $cursor) {
        pageInfo { hasNextPage endCursor }
        nodes {
          id
          project { id }
          start: fieldValueByName(name: "Start date") {
            ... on ProjectV2ItemFieldDateValue { date }
          }
          target: fieldValueByName(name: "Target date") {
            ... on ProjectV2ItemFieldDateValue { date }
          }
        }
      }
    }
  }
}
"""

SET_DATE = """
mutation($project: ID!, $item: ID!, $field: ID!, $date: Date!) {
  updateProjectV2ItemFieldValue(input: {
    projectId: $project, itemId: $item, fieldId: $field, value: { date: $date }
  }) { projectV2Item { id } }
}
"""


def graphql(query, variables):
    """Send a GraphQL request and avoid including private project data in logs."""
    request = Request(
        "https://api.github.com/graphql",
        data=json.dumps({"query": query, "variables": variables}).encode(),
        headers={"Authorization": f"Bearer {os.environ['GH_TOKEN']}",
                 "Content-Type": "application/json", "User-Agent": "FastXML issue dates"},
    )
    with urlopen(request, timeout=30) as response:
        result = json.load(response)
    if result.get("errors"):
        raise RuntimeError("GitHub GraphQL request failed. Check project access and configuration.")
    return result["data"]


def issue_category(event):
    """Classify the transition by the delivered category or completed close reason."""
    if event["action"] == "closed":
        return "completed" if event["issue"].get("state_reason") == "completed" else None
    return (event.get("status") or {}).get("category")


def find_item(project_id, issue_id):
    """Find the issue's existing item in the configured project, across all pages."""
    cursor = None
    while True:
        data = graphql(ITEM_QUERY, {"issue": issue_id, "cursor": cursor})
        connection = data["node"]["projectItems"]
        for item in connection["nodes"]:
            if item["project"]["id"] == project_id:
                return item
        if not connection["pageInfo"]["hasNextPage"]:
            return None
        cursor = connection["pageInfo"]["endCursor"]


def update_dates(graphql_request, project, item, category, today):
    """Fill only currently empty date fields required by the transition."""
    if category not in ("started", "completed"):
        return
    fields = ["start", "target"] if category == "completed" else ["start"]
    for field in fields:
        definition = project.get(field)
        if not definition or definition.get("dataType") != "DATE":
            raise RuntimeError(f"Expected a date field for {field} in the configured project.")
    for field in fields:
        if item[field] and item[field].get("date"):
            continue
        graphql_request(SET_DATE, {"project": project["id"], "item": item["id"],
                                  "field": project[field]["id"], "date": today})
        print(f"Set missing {field} date.")


def main():
    """Apply one issue event to its project item, without backfilling other issues."""
    with open(os.environ["GITHUB_EVENT_PATH"], encoding="utf-8") as event_file:
        event = json.load(event_file)
    category = issue_category(event)
    if category not in ("started", "completed"):
        return
    if not os.environ.get("GH_TOKEN") or not os.environ.get("PROJECT_NUMBER"):
        raise RuntimeError("Configure the PROJECT_TOKEN secret and PROJECT_NUMBER variable.")

    project = graphql(PROJECT_QUERY, {"owner": os.environ["GITHUB_REPOSITORY_OWNER"],
                                     "number": int(os.environ["PROJECT_NUMBER"])})["user"]["projectV2"]
    if not project:
        raise RuntimeError("The configured project could not be found or accessed.")

    # Auto-add can be completed shortly after the issue status event is delivered.
    for attempt in range(3):
        item = find_item(project["id"], event["issue"]["node_id"])
        if item:
            break
        if attempt < 2:
            time.sleep(5)
    else:
        print("Issue is not in the configured project.")
        return

    timezone = ZoneInfo("Europe/Berlin")
    today = datetime.now(timezone).date().isoformat()
    if category == "completed" and event["issue"].get("closed_at"):
        # Preserve the completion day even if a workflow is queued across midnight.
        today = datetime.fromisoformat(event["issue"]["closed_at"]).astimezone(timezone).date().isoformat()
    update_dates(graphql, project, item, category, today)


if __name__ == "__main__":
    main()
