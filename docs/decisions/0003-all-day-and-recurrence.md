# All-day events and recurring reminders

All-day events store an inclusive local start date, an exclusive local end date, and an IANA time zone. Their UTC bounds are resolved from local midnight; durations can therefore differ from multiples of 24 hours across offset changes.

Recurring reminders support daily and weekly intervals. Each rule stores its intended local wall-clock time independently of its UTC occurrence, so a daylight-saving transition does not permanently shift future occurrences. A nonexistent local time advances to the first valid minute; an ambiguous local time selects the earlier instant. Completing an occurrence manually advances exactly once and assigns a new delivery key. Automatic in-window notification advances to the first future occurrence; missed occurrences are represented by one notification. End dates, arbitrary intervals, editing a recurring schedule, and operating-system notifications are future work.

Schema 2 represents a recurrence as a JSON object with `frequency` (`daily` or `weekly`) and `local_time` (`HH:mm:ss.fffffff`). The parser rejects unknown and duplicate fields. Existing one-time reminders remain one-time reminders. An existing version 1 database receives a verified backup before its transactional migration to version 2.
