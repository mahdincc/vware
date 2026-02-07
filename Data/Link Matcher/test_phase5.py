"""
Phase 5 Test Script - CLI & Automation

Tests the CLI and automation system:
1. Module imports
2. BatchRunner
3. ResultMerger
4. TaskScheduler
5. TaskRunner
6. CLI structure
7. Integration
"""

import sys
import os
import tempfile
from pathlib import Path
from datetime import datetime

# Add link_matcher to path
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))


def test_imports():
    """Test that all Phase 5 modules can be imported"""
    print("\n" + "=" * 60)
    print("TEST 1: Module Imports")
    print("=" * 60)

    try:
        from link_matcher.automation import (
            BatchRunner,
            ResultMerger,
            RunResult,
            BatchResult,
            MergeResult,
            TaskScheduler,
            TaskRunner,
            TaskResult,
            TaskStatus,
            ScheduledTask,
            create_default_scheduler,
        )
        print("\n[OK] All Phase 5 modules imported successfully")

        print(f"\nClasses available:")
        print(f"  - BatchRunner, ResultMerger")
        print(f"  - RunResult, BatchResult, MergeResult")
        print(f"  - TaskScheduler, TaskRunner")
        print(f"  - TaskResult, TaskStatus, ScheduledTask")

        return True
    except ImportError as e:
        print(f"\n[X] Import error: {e}")
        import traceback
        traceback.print_exc()
        return False


def test_run_result():
    """Test RunResult dataclass"""
    print("\n" + "=" * 60)
    print("TEST 2: RunResult")
    print("=" * 60)

    from link_matcher.automation import RunResult

    result = RunResult(
        supplier='technolife',
        success=True,
        new_matches=150,
        total_rows=1000,
        already_filled=500,
        no_match=350,
        coverage_pct=65.0,
        qc_passed=145,
        qc_failed=5,
        qc_rate=96.7,
        duration_seconds=12.5,
    )

    print(f"\nRunResult created:")
    print(f"  Supplier: {result.supplier}")
    print(f"  Success: {result.success}")
    print(f"  New matches: {result.new_matches}")
    print(f"  Coverage: {result.coverage_pct}%")
    print(f"  QC Rate: {result.qc_rate}%")

    # Test to_dict
    d = result.to_dict()
    assert 'supplier' in d
    assert 'new_matches' in d
    print(f"\nto_dict() keys: {len(d)}")

    print("\n[OK] RunResult tests passed")
    return True


def test_batch_runner():
    """Test BatchRunner"""
    print("\n" + "=" * 60)
    print("TEST 3: BatchRunner")
    print("=" * 60)

    from link_matcher.automation import BatchRunner

    runner = BatchRunner()

    # Test getting enabled suppliers
    suppliers = runner.get_enabled_suppliers()
    print(f"\nEnabled suppliers: {len(suppliers)}")
    for s in suppliers[:5]:
        print(f"  - {s}")
    if len(suppliers) > 5:
        print(f"  ... and {len(suppliers) - 5} more")

    # Test running (will use simulation mode)
    print("\nRunning simulation for 2 suppliers...")

    progress_log = []
    def progress_callback(name, current, total, status):
        progress_log.append((name, current, total, status))
        print(f"  [{current}/{total}] {name}: {status}")

    results = runner.run(
        suppliers=['technolife', 'farnaa'],
        parallel=False,
        progress_callback=progress_callback
    )

    print(f"\nResults: {len(results)} suppliers")
    for name, result in results.items():
        status = "OK" if result.success else "FAIL"
        print(f"  {name}: {status}")

    assert len(progress_log) >= 2, "Progress callback not called"

    print("\n[OK] BatchRunner tests passed")
    return True


def test_result_merger():
    """Test ResultMerger"""
    print("\n" + "=" * 60)
    print("TEST 4: ResultMerger")
    print("=" * 60)

    from link_matcher.automation import ResultMerger

    # Create temp directory with mock result files
    with tempfile.TemporaryDirectory() as tmpdir:
        tmpdir = Path(tmpdir)

        # Create mock CSV files
        for supplier in ['supplier1', 'supplier2']:
            csv_path = tmpdir / f'Result_Template_{supplier}_filled.csv'
            with open(csv_path, 'w', encoding='utf-8') as f:
                f.write('6-Snappshop ID,Name,37-Technolife Link\n')
                f.write(f'id1,Product 1,https://example.com/{supplier}/1\n')
                f.write(f'id2,Product 2,https://example.com/{supplier}/2\n')

        # Test merger
        merger = ResultMerger(results_dir=tmpdir)
        result = merger.merge_all(output_dir=tmpdir / 'merged')

        print(f"\nMerge result:")
        print(f"  Success: {result.success}")
        print(f"  Supplier count: {result.supplier_count}")
        print(f"  Total rows: {result.total_rows}")
        if result.output_path:
            print(f"  Output: {result.output_path.name}")

        assert result.success, f"Merge failed: {result.error}"
        assert result.supplier_count == 2
        # Should be 2 rows after deduplication
        assert result.total_rows == 2

    print("\n[OK] ResultMerger tests passed")
    return True


def test_task_scheduler():
    """Test TaskScheduler"""
    print("\n" + "=" * 60)
    print("TEST 5: TaskScheduler")
    print("=" * 60)

    from link_matcher.automation import TaskScheduler, TaskStatus

    # Create temp file for state
    with tempfile.NamedTemporaryFile(mode='w', suffix='.json', delete=False) as f:
        f.write('{}')
        temp_state = Path(f.name)

    try:
        scheduler = TaskScheduler(state_file=temp_state)

        # Add a test task
        def test_task():
            return "task_completed"

        scheduler.add_task(
            task_id='test_task',
            name='Test Task',
            func=test_task,
            schedule='interval:1h',
            enabled=True,
        )

        print(f"\nAdded test task")

        # Check status
        status = scheduler.get_status()
        print(f"Scheduler status:")
        print(f"  Running: {status['running']}")
        print(f"  Task count: {status['task_count']}")
        print(f"  Has APScheduler: {status['has_apscheduler']}")

        # Run task manually
        result = scheduler.run_task('test_task')
        print(f"\nTask result:")
        print(f"  Status: {result.status.value}")
        print(f"  Result: {result.result}")
        print(f"  Duration: {result.duration_seconds:.3f}s")

        assert result.status == TaskStatus.COMPLETED
        assert result.result == "task_completed"

        # Test enable/disable
        scheduler.disable_task('test_task')
        assert not scheduler.tasks['test_task'].enabled
        scheduler.enable_task('test_task')
        assert scheduler.tasks['test_task'].enabled

        # Clean up
        temp_state.unlink()

    except Exception as e:
        print(f"\n[X] Error: {e}")
        import traceback
        traceback.print_exc()
        return False

    print("\n[OK] TaskScheduler tests passed")
    return True


def test_task_runner():
    """Test TaskRunner"""
    print("\n" + "=" * 60)
    print("TEST 6: TaskRunner")
    print("=" * 60)

    from link_matcher.automation import TaskRunner, TaskStatus

    runner = TaskRunner()

    # Run a successful task
    def success_task(x, y):
        return x + y

    result1 = runner.run('add_numbers', success_task, 5, 3)
    print(f"\nTask 1 (success):")
    print(f"  Status: {result1.status.value}")
    print(f"  Result: {result1.result}")

    assert result1.status == TaskStatus.COMPLETED
    assert result1.result == 8

    # Run a failing task
    def fail_task():
        raise ValueError("Test error")

    result2 = runner.run('failing_task', fail_task)
    print(f"\nTask 2 (failure):")
    print(f"  Status: {result2.status.value}")
    print(f"  Error: {result2.error}")

    assert result2.status == TaskStatus.FAILED
    assert "Test error" in result2.error

    # Check history
    history = runner.get_history()
    print(f"\nTask history: {len(history)} entries")
    assert len(history) == 2

    print("\n[OK] TaskRunner tests passed")
    return True


def test_cli_structure():
    """Test CLI structure (without running)"""
    print("\n" + "=" * 60)
    print("TEST 7: CLI Structure")
    print("=" * 60)

    # Check CLI file exists
    cli_path = Path(__file__).parent / 'cli.py'
    assert cli_path.exists(), "cli.py not found"

    # Check run.py exists
    run_path = Path(__file__).parent / 'run.py'
    assert run_path.exists(), "run.py not found"

    # Import CLI module
    import cli

    print(f"\nCLI module loaded: {cli.__file__}")
    print(f"  Has click: {cli.HAS_CLICK}")

    if cli.HAS_CLICK:
        # Check commands are defined
        commands = list(cli.cli.commands.keys())
        print(f"\nCLI commands: {len(commands)}")
        for cmd in sorted(commands):
            print(f"  - {cmd}")

        expected_commands = ['run', 'fetch-sitemap', 'dashboard', 'status', 'merge']
        for expected in expected_commands:
            assert expected in commands, f"Missing command: {expected}"

    print("\n[OK] CLI structure tests passed")
    return True


def test_integration():
    """Test integration between components"""
    print("\n" + "=" * 60)
    print("TEST 8: Integration")
    print("=" * 60)

    from link_matcher.automation import (
        BatchRunner,
        TaskRunner,
        TaskScheduler,
        create_default_scheduler,
    )

    # Test creating default scheduler
    scheduler = create_default_scheduler()
    status = scheduler.get_status()

    print(f"\nDefault scheduler:")
    print(f"  Task count: {status['task_count']}")
    for task_id, info in status['tasks'].items():
        print(f"  - {task_id}: {info['name']} ({info['schedule']})")

    # Test running batch via task runner
    runner = TaskRunner()
    batch_runner = BatchRunner()

    def run_batch():
        return batch_runner.run(
            suppliers=['technolife'],
            parallel=False
        )

    result = runner.run('batch_test', run_batch)
    print(f"\nBatch via TaskRunner:")
    print(f"  Status: {result.status.value}")
    print(f"  Duration: {result.duration_seconds:.2f}s")

    # Result should be a dict with supplier results
    if result.result:
        print(f"  Suppliers: {list(result.result.keys())}")

    print("\n[OK] Integration tests passed")
    return True


def main():
    """Run all tests"""
    print("=" * 60)
    print("Phase 5 Test Suite - CLI & Automation")
    print("=" * 60)

    tests = [
        ("Module Imports", test_imports),
        ("RunResult", test_run_result),
        ("BatchRunner", test_batch_runner),
        ("ResultMerger", test_result_merger),
        ("TaskScheduler", test_task_scheduler),
        ("TaskRunner", test_task_runner),
        ("CLI Structure", test_cli_structure),
        ("Integration", test_integration),
    ]

    results = []
    for name, test_func in tests:
        try:
            passed = test_func()
            results.append((name, passed, None))
        except Exception as e:
            results.append((name, False, str(e)))
            import traceback
            traceback.print_exc()

    # Summary
    print("\n" + "=" * 60)
    print("TEST SUMMARY")
    print("=" * 60)

    passed = sum(1 for _, p, _ in results if p)
    total = len(results)

    for name, p, error in results:
        status = "[OK] PASS" if p else "[X] FAIL"
        print(f"  {status}: {name}")
        if error:
            print(f"         Error: {error}")

    print(f"\nTotal: {passed}/{total} passed")
    print("=" * 60)

    # Note about click
    try:
        import click
        print("\nNote: click is installed, full CLI available")
    except ImportError:
        print("\nNote: Install click for full CLI: pip install click")

    return passed == total


if __name__ == '__main__':
    success = main()
    sys.exit(0 if success else 1)
