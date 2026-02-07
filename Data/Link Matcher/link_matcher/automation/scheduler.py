"""
Task Scheduler - Schedule and run automated tasks

Supports:
- Cron-style scheduling
- One-time scheduled runs
- Task dependency management
- Notification on completion
"""

from typing import Dict, List, Optional, Callable, Any
from pathlib import Path
from dataclasses import dataclass, field
from datetime import datetime, timedelta
from enum import Enum
import json
import threading
import time
import sys

# Optional scheduler import
try:
    from apscheduler.schedulers.background import BackgroundScheduler
    from apscheduler.triggers.cron import CronTrigger
    from apscheduler.triggers.interval import IntervalTrigger
    HAS_APSCHEDULER = True
except ImportError:
    HAS_APSCHEDULER = False


class TaskStatus(Enum):
    """Status of a scheduled task"""
    PENDING = 'pending'
    RUNNING = 'running'
    COMPLETED = 'completed'
    FAILED = 'failed'
    CANCELLED = 'cancelled'


@dataclass
class TaskResult:
    """Result of a task execution"""
    task_id: str
    status: TaskStatus
    started_at: Optional[str] = None
    finished_at: Optional[str] = None
    duration_seconds: float = 0.0
    result: Any = None
    error: Optional[str] = None

    def to_dict(self) -> dict:
        return {
            'task_id': self.task_id,
            'status': self.status.value,
            'started_at': self.started_at,
            'finished_at': self.finished_at,
            'duration_seconds': self.duration_seconds,
            'result': self.result,
            'error': self.error,
        }


@dataclass
class ScheduledTask:
    """Definition of a scheduled task"""
    task_id: str
    name: str
    func: Callable
    schedule: str  # cron expression or 'interval:Xh' or 'interval:Xm'
    enabled: bool = True
    last_run: Optional[str] = None
    next_run: Optional[str] = None
    run_count: int = 0
    args: tuple = field(default_factory=tuple)
    kwargs: dict = field(default_factory=dict)


class TaskScheduler:
    """
    Schedule and manage automated tasks.

    Uses APScheduler if available, otherwise provides
    a simple interval-based scheduler.
    """

    def __init__(self, state_file: Path = None):
        """
        Initialize scheduler.

        Args:
            state_file: Path to save scheduler state
        """
        self.state_file = state_file or Path('output/scheduler_state.json')
        self.tasks: Dict[str, ScheduledTask] = {}
        self.results: Dict[str, TaskResult] = {}
        self._scheduler = None
        self._running = False
        self._thread = None

        self._load_state()

    def _load_state(self) -> None:
        """Load scheduler state from file"""
        if self.state_file.exists():
            try:
                with open(self.state_file, 'r', encoding='utf-8') as f:
                    data = json.load(f)
                    # Restore last run times
                    for task_id, info in data.get('tasks', {}).items():
                        if task_id in self.tasks:
                            self.tasks[task_id].last_run = info.get('last_run')
                            self.tasks[task_id].run_count = info.get('run_count', 0)
            except (json.JSONDecodeError, KeyError):
                pass

    def _save_state(self) -> None:
        """Save scheduler state to file"""
        self.state_file.parent.mkdir(parents=True, exist_ok=True)

        data = {
            'updated_at': datetime.now().isoformat(),
            'tasks': {
                task_id: {
                    'name': task.name,
                    'last_run': task.last_run,
                    'run_count': task.run_count,
                    'enabled': task.enabled,
                }
                for task_id, task in self.tasks.items()
            }
        }

        with open(self.state_file, 'w', encoding='utf-8') as f:
            json.dump(data, f, indent=2)

    def add_task(
        self,
        task_id: str,
        name: str,
        func: Callable,
        schedule: str,
        enabled: bool = True,
        args: tuple = (),
        kwargs: dict = None
    ) -> None:
        """
        Add a scheduled task.

        Args:
            task_id: Unique task identifier
            name: Human-readable name
            func: Function to execute
            schedule: Cron expression or 'interval:Xh/Xm'
            enabled: Whether task is enabled
            args: Positional arguments for func
            kwargs: Keyword arguments for func
        """
        self.tasks[task_id] = ScheduledTask(
            task_id=task_id,
            name=name,
            func=func,
            schedule=schedule,
            enabled=enabled,
            args=args,
            kwargs=kwargs or {},
        )

    def remove_task(self, task_id: str) -> bool:
        """Remove a task"""
        if task_id in self.tasks:
            del self.tasks[task_id]
            self._save_state()
            return True
        return False

    def enable_task(self, task_id: str) -> bool:
        """Enable a task"""
        if task_id in self.tasks:
            self.tasks[task_id].enabled = True
            self._save_state()
            return True
        return False

    def disable_task(self, task_id: str) -> bool:
        """Disable a task"""
        if task_id in self.tasks:
            self.tasks[task_id].enabled = False
            self._save_state()
            return True
        return False

    def run_task(self, task_id: str) -> TaskResult:
        """
        Run a task immediately.

        Args:
            task_id: Task to run

        Returns:
            TaskResult
        """
        if task_id not in self.tasks:
            return TaskResult(
                task_id=task_id,
                status=TaskStatus.FAILED,
                error=f"Task not found: {task_id}"
            )

        task = self.tasks[task_id]
        started_at = datetime.now()

        result = TaskResult(
            task_id=task_id,
            status=TaskStatus.RUNNING,
            started_at=started_at.isoformat(),
        )

        try:
            # Execute task
            output = task.func(*task.args, **task.kwargs)

            finished_at = datetime.now()
            result.status = TaskStatus.COMPLETED
            result.finished_at = finished_at.isoformat()
            result.duration_seconds = (finished_at - started_at).total_seconds()
            result.result = output

            # Update task state
            task.last_run = started_at.isoformat()
            task.run_count += 1

        except Exception as e:
            finished_at = datetime.now()
            result.status = TaskStatus.FAILED
            result.finished_at = finished_at.isoformat()
            result.duration_seconds = (finished_at - started_at).total_seconds()
            result.error = str(e)

        self.results[task_id] = result
        self._save_state()

        return result

    def start(self) -> None:
        """Start the scheduler"""
        if self._running:
            return

        if HAS_APSCHEDULER:
            self._start_apscheduler()
        else:
            self._start_simple_scheduler()

        self._running = True

    def stop(self) -> None:
        """Stop the scheduler"""
        self._running = False

        if self._scheduler and HAS_APSCHEDULER:
            self._scheduler.shutdown()
            self._scheduler = None

    def _start_apscheduler(self) -> None:
        """Start using APScheduler"""
        self._scheduler = BackgroundScheduler()

        for task_id, task in self.tasks.items():
            if not task.enabled:
                continue

            trigger = self._parse_schedule(task.schedule)
            if trigger:
                self._scheduler.add_job(
                    self._task_wrapper,
                    trigger,
                    args=[task_id],
                    id=task_id,
                    name=task.name,
                )

        self._scheduler.start()

    def _start_simple_scheduler(self) -> None:
        """Start simple interval-based scheduler"""
        self._thread = threading.Thread(target=self._simple_loop, daemon=True)
        self._thread.start()

    def _simple_loop(self) -> None:
        """Simple scheduler loop"""
        intervals = {}

        for task_id, task in self.tasks.items():
            if not task.enabled:
                continue

            # Parse interval
            interval_seconds = self._parse_interval(task.schedule)
            if interval_seconds:
                intervals[task_id] = {
                    'interval': interval_seconds,
                    'last_run': 0,
                }

        while self._running:
            now = time.time()

            for task_id, info in intervals.items():
                if now - info['last_run'] >= info['interval']:
                    self.run_task(task_id)
                    info['last_run'] = now

            time.sleep(60)  # Check every minute

    def _parse_schedule(self, schedule: str):
        """Parse schedule string to APScheduler trigger"""
        if not HAS_APSCHEDULER:
            return None

        if schedule.startswith('interval:'):
            # Parse interval format
            interval_str = schedule[9:]
            seconds = self._parse_interval(schedule)
            if seconds:
                return IntervalTrigger(seconds=seconds)
        else:
            # Assume cron expression
            try:
                return CronTrigger.from_crontab(schedule)
            except Exception:
                return None

        return None

    def _parse_interval(self, schedule: str) -> Optional[int]:
        """Parse interval string to seconds"""
        if not schedule.startswith('interval:'):
            return None

        interval_str = schedule[9:].lower()

        try:
            if interval_str.endswith('h'):
                return int(interval_str[:-1]) * 3600
            elif interval_str.endswith('m'):
                return int(interval_str[:-1]) * 60
            elif interval_str.endswith('s'):
                return int(interval_str[:-1])
            elif interval_str.endswith('d'):
                return int(interval_str[:-1]) * 86400
            else:
                return int(interval_str)
        except ValueError:
            return None

    def _task_wrapper(self, task_id: str) -> None:
        """Wrapper for scheduled task execution"""
        self.run_task(task_id)

    def get_status(self) -> Dict[str, Any]:
        """Get scheduler status"""
        return {
            'running': self._running,
            'has_apscheduler': HAS_APSCHEDULER,
            'task_count': len(self.tasks),
            'enabled_count': sum(1 for t in self.tasks.values() if t.enabled),
            'tasks': {
                task_id: {
                    'name': task.name,
                    'schedule': task.schedule,
                    'enabled': task.enabled,
                    'last_run': task.last_run,
                    'run_count': task.run_count,
                }
                for task_id, task in self.tasks.items()
            }
        }

    def get_task_result(self, task_id: str) -> Optional[TaskResult]:
        """Get result of last task execution"""
        return self.results.get(task_id)


def create_default_scheduler() -> TaskScheduler:
    """
    Create scheduler with default tasks.

    Returns:
        Configured TaskScheduler
    """
    scheduler = TaskScheduler()

    # Import tasks
    from .runner import BatchRunner

    runner = BatchRunner()

    # Daily matching task
    def daily_match():
        results = runner.run_batch(parallel=True)
        return results.to_dict()

    scheduler.add_task(
        task_id='daily_match',
        name='Daily Link Matching',
        func=daily_match,
        schedule='0 2 * * *',  # 2 AM daily
        enabled=False,  # Disabled by default
    )

    # Weekly sitemap refresh
    def weekly_sitemap_refresh():
        from link_matcher.sitemap import SitemapFetcher, SitemapScheduler

        fetcher = SitemapFetcher()
        sm_scheduler = SitemapScheduler()

        stale = sm_scheduler.get_stale_suppliers()
        if stale:
            results = fetcher.fetch_sync(stale)
            return {name: r.url_count for name, r in results.items() if r.success}
        return {}

    scheduler.add_task(
        task_id='weekly_sitemap',
        name='Weekly Sitemap Refresh',
        func=weekly_sitemap_refresh,
        schedule='0 1 * * 0',  # Sunday 1 AM
        enabled=False,
    )

    # Generate dashboard after matching
    def generate_dashboard():
        from link_matcher.reports import DashboardBuilder, HistoryTracker, ReportSummary

        tracker = HistoryTracker()
        latest = tracker.get_latest_run()

        if latest:
            builder = DashboardBuilder()
            # Build minimal summary for dashboard
            summary = ReportSummary(
                generated_at=datetime.now().isoformat(),
                total_coverage_pct=latest.coverage_pct,
                avg_qc_rate=latest.avg_qc_rate,
            )
            path = builder.build(summary)
            return str(path)
        return None

    scheduler.add_task(
        task_id='generate_dashboard',
        name='Generate Dashboard',
        func=generate_dashboard,
        schedule='interval:1h',  # Every hour
        enabled=False,
    )

    return scheduler


class TaskRunner:
    """
    Simple task runner for one-time or immediate execution.

    Use this when you don't need scheduled tasks, just
    immediate execution with tracking.
    """

    def __init__(self):
        self.history: List[TaskResult] = []

    def run(self, name: str, func: Callable, *args, **kwargs) -> TaskResult:
        """
        Run a task and track result.

        Args:
            name: Task name
            func: Function to run
            *args: Arguments
            **kwargs: Keyword arguments

        Returns:
            TaskResult
        """
        task_id = f"{name}_{datetime.now().strftime('%Y%m%d_%H%M%S')}"
        started_at = datetime.now()

        result = TaskResult(
            task_id=task_id,
            status=TaskStatus.RUNNING,
            started_at=started_at.isoformat(),
        )

        try:
            output = func(*args, **kwargs)
            result.status = TaskStatus.COMPLETED
            result.result = output
        except Exception as e:
            result.status = TaskStatus.FAILED
            result.error = str(e)

        finished_at = datetime.now()
        result.finished_at = finished_at.isoformat()
        result.duration_seconds = (finished_at - started_at).total_seconds()

        self.history.append(result)

        return result

    def get_history(self, limit: int = 10) -> List[TaskResult]:
        """Get recent task history"""
        return list(reversed(self.history[-limit:]))
