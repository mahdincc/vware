"""
Automation modules for Link Matcher

Provides:
- BatchRunner: Run matchers for multiple suppliers
- ResultMerger: Merge results from multiple suppliers
- TaskScheduler: Schedule automated tasks
- TaskRunner: Simple task execution with tracking
"""

from .runner import (
    BatchRunner,
    ResultMerger,
    RunResult,
    BatchResult,
    MergeResult,
)

from .scheduler import (
    TaskScheduler,
    TaskRunner,
    TaskResult,
    TaskStatus,
    ScheduledTask,
    create_default_scheduler,
)

__all__ = [
    # Runner
    'BatchRunner',
    'ResultMerger',
    'RunResult',
    'BatchResult',
    'MergeResult',
    # Scheduler
    'TaskScheduler',
    'TaskRunner',
    'TaskResult',
    'TaskStatus',
    'ScheduledTask',
    'create_default_scheduler',
]
