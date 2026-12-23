"""Synthetic acceptance cases for the issue date workflow."""

import unittest
from unittest.mock import Mock

from project_issue_dates import issue_category, update_dates


class ProjectIssueDatesTests(unittest.TestCase):
    """Verify which project dates may be changed for each issue transition."""

    def test_completed_close_and_status_change_events(self):
        """Use the transition status and ignore closures without completion."""
        event = {"action": "status_changed", "status": {"category": "started"},
                 "issue": {"status": {"category": "completed"}}}
        self.assertEqual("started", issue_category(event))
        for reason in ("completed", "not_planned", "duplicate"):
            with self.subTest(reason=reason):
                event = {"action": "closed", "issue": {"state_reason": reason}}
                self.assertEqual("completed" if reason == "completed" else None, issue_category(event))

    def test_status_categories_and_existing_dates(self):
        """Fill only missing dates for started and successfully completed issues."""
        cases = [
            ("backlog", None, None, []),
            ("planned", None, None, []),
            ("started", None, None, ["start"]),
            ("started", {"date": "2026-01-01"}, None, []),
            ("completed", None, None, ["start", "target"]),
            ("completed", {"date": "2026-01-01"}, None, ["target"]),
            ("completed", None, {"date": "2026-02-01"}, ["start"]),
            ("completed", {"date": "2026-01-01"}, {"date": "2026-02-01"}, []),
            ("not_planned", None, None, []),
            ("duplicate", None, None, []),
        ]
        for category, start, target, expected in cases:
            with self.subTest(category=category, start=start, target=target):
                graphql = Mock()
                project = {"id": "project", "start": {"id": "start", "dataType": "DATE"},
                           "target": {"id": "target", "dataType": "DATE"}}
                item = {"id": "item", "start": start, "target": target}
                update_dates(graphql, project, item, category, "2026-12-23")
                self.assertEqual(expected, [call.args[1]["field"] for call in graphql.call_args_list])
                for call in graphql.call_args_list:
                    self.assertEqual("2026-12-23", call.args[1]["date"])


if __name__ == "__main__":
    unittest.main()
