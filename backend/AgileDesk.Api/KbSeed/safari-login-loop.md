# Known issue: login loop in Safari

## Symptoms
After entering the correct password the page reloads and shows the login form again. This only happens in Safari with "Prevent cross-site tracking" turned on and a stale cookie from an older session.

## Workaround
Clear cookies for this site in Safari (Settings, Privacy, Manage Website Data), then log in again. Using a private window also works.

## Status
A fix is planned. Until then, agents can share the workaround and mention that no data is lost.
