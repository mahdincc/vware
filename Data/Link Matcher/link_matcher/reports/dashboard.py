"""
Dashboard Builder - Generate HTML dashboards

Creates interactive HTML dashboards with:
- Overview metrics
- Per-supplier cards
- Issue breakdowns
- Trend charts (using Chart.js)
"""

from typing import Dict, List, Optional, Any
from pathlib import Path
from datetime import datetime
import json

from .generator import ReportSummary, SupplierStats


class DashboardBuilder:
    """
    Build HTML dashboards from report data.

    Uses embedded templates (no external dependencies).
    """

    def __init__(self, output_dir: Path = None):
        """
        Initialize dashboard builder.

        Args:
            output_dir: Directory to save dashboards
        """
        self.output_dir = Path(output_dir) if output_dir else Path('output/reports')

    def build(
        self,
        summary: ReportSummary,
        trends: Dict[str, List[dict]] = None,
        output_path: Path = None
    ) -> Path:
        """
        Build HTML dashboard.

        Args:
            summary: ReportSummary with data
            trends: Optional historical trend data
            output_path: Path for output file

        Returns:
            Path to generated HTML file
        """
        if output_path is None:
            output_path = self.output_dir / 'dashboard.html'

        output_path = Path(output_path)
        output_path.parent.mkdir(parents=True, exist_ok=True)

        html = self._render_dashboard(summary, trends or {})

        with open(output_path, 'w', encoding='utf-8') as f:
            f.write(html)

        return output_path

    def _render_dashboard(
        self,
        summary: ReportSummary,
        trends: Dict[str, List[dict]]
    ) -> str:
        """Render the dashboard HTML"""
        # Generate supplier cards
        supplier_cards = self._render_supplier_cards(summary.suppliers)

        # Generate issues table
        issues_table = self._render_issues_table(summary.issues_summary)

        # Generate chart data
        chart_data = self._generate_chart_data(summary, trends)

        html = f'''<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>VWare Link Matcher Dashboard</title>
    <script src="https://cdn.jsdelivr.net/npm/chart.js"></script>
    <style>
        :root {{
            --primary: #2563eb;
            --success: #16a34a;
            --warning: #ca8a04;
            --danger: #dc2626;
            --bg: #f8fafc;
            --card-bg: #ffffff;
            --text: #1e293b;
            --text-muted: #64748b;
            --border: #e2e8f0;
        }}

        * {{
            margin: 0;
            padding: 0;
            box-sizing: border-box;
        }}

        body {{
            font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
            background: var(--bg);
            color: var(--text);
            line-height: 1.6;
        }}

        .container {{
            max-width: 1400px;
            margin: 0 auto;
            padding: 20px;
        }}

        header {{
            background: var(--primary);
            color: white;
            padding: 20px;
            margin-bottom: 30px;
        }}

        header h1 {{
            font-size: 1.8rem;
            font-weight: 600;
        }}

        header p {{
            opacity: 0.9;
            font-size: 0.9rem;
        }}

        .overview {{
            display: grid;
            grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
            gap: 20px;
            margin-bottom: 30px;
        }}

        .metric-card {{
            background: var(--card-bg);
            border-radius: 12px;
            padding: 24px;
            box-shadow: 0 1px 3px rgba(0,0,0,0.1);
        }}

        .metric-card h3 {{
            font-size: 0.85rem;
            text-transform: uppercase;
            letter-spacing: 0.5px;
            color: var(--text-muted);
            margin-bottom: 8px;
        }}

        .metric-card .value {{
            font-size: 2.5rem;
            font-weight: 700;
            color: var(--primary);
        }}

        .metric-card .value.success {{ color: var(--success); }}
        .metric-card .value.warning {{ color: var(--warning); }}
        .metric-card .value.danger {{ color: var(--danger); }}

        .section-title {{
            font-size: 1.3rem;
            font-weight: 600;
            margin-bottom: 20px;
            padding-bottom: 10px;
            border-bottom: 2px solid var(--border);
        }}

        .suppliers-grid {{
            display: grid;
            grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
            gap: 20px;
            margin-bottom: 30px;
        }}

        .supplier-card {{
            background: var(--card-bg);
            border-radius: 12px;
            padding: 20px;
            box-shadow: 0 1px 3px rgba(0,0,0,0.1);
        }}

        .supplier-card h4 {{
            font-size: 1.1rem;
            margin-bottom: 15px;
            color: var(--text);
        }}

        .supplier-card .metrics {{
            display: grid;
            grid-template-columns: 1fr 1fr;
            gap: 10px;
        }}

        .supplier-card .metric {{
            text-align: center;
            padding: 10px;
            background: var(--bg);
            border-radius: 8px;
        }}

        .supplier-card .metric .label {{
            font-size: 0.75rem;
            color: var(--text-muted);
            text-transform: uppercase;
        }}

        .supplier-card .metric .val {{
            font-size: 1.3rem;
            font-weight: 600;
        }}

        .progress-bar {{
            height: 8px;
            background: var(--bg);
            border-radius: 4px;
            margin-top: 15px;
            overflow: hidden;
        }}

        .progress-bar .fill {{
            height: 100%;
            background: var(--primary);
            border-radius: 4px;
            transition: width 0.3s ease;
        }}

        .charts-section {{
            display: grid;
            grid-template-columns: 1fr 1fr;
            gap: 20px;
            margin-bottom: 30px;
        }}

        @media (max-width: 900px) {{
            .charts-section {{
                grid-template-columns: 1fr;
            }}
        }}

        .chart-card {{
            background: var(--card-bg);
            border-radius: 12px;
            padding: 20px;
            box-shadow: 0 1px 3px rgba(0,0,0,0.1);
        }}

        .chart-card h4 {{
            margin-bottom: 15px;
            font-size: 1rem;
        }}

        .issues-section {{
            background: var(--card-bg);
            border-radius: 12px;
            padding: 20px;
            box-shadow: 0 1px 3px rgba(0,0,0,0.1);
            margin-bottom: 30px;
        }}

        table {{
            width: 100%;
            border-collapse: collapse;
        }}

        th, td {{
            padding: 12px;
            text-align: left;
            border-bottom: 1px solid var(--border);
        }}

        th {{
            font-weight: 600;
            color: var(--text-muted);
            font-size: 0.85rem;
            text-transform: uppercase;
        }}

        tr:hover {{
            background: var(--bg);
        }}

        .badge {{
            display: inline-block;
            padding: 4px 10px;
            border-radius: 20px;
            font-size: 0.8rem;
            font-weight: 500;
        }}

        .badge-error {{ background: #fee2e2; color: var(--danger); }}
        .badge-warning {{ background: #fef3c7; color: var(--warning); }}
        .badge-info {{ background: #dbeafe; color: var(--primary); }}

        footer {{
            text-align: center;
            padding: 20px;
            color: var(--text-muted);
            font-size: 0.85rem;
        }}
    </style>
</head>
<body>
    <header>
        <div class="container">
            <h1>VWare Link Matcher Dashboard</h1>
            <p>Generated: {summary.generated_at}</p>
        </div>
    </header>

    <div class="container">
        <section class="overview">
            <div class="metric-card">
                <h3>Total Suppliers</h3>
                <div class="value">{summary.total_suppliers}</div>
            </div>
            <div class="metric-card">
                <h3>Total Coverage</h3>
                <div class="value {self._get_coverage_class(summary.total_coverage_pct)}">{summary.total_coverage_pct}%</div>
            </div>
            <div class="metric-card">
                <h3>Average QC Rate</h3>
                <div class="value {self._get_qc_class(summary.avg_qc_rate)}">{summary.avg_qc_rate}%</div>
            </div>
            <div class="metric-card">
                <h3>New Fills</h3>
                <div class="value">{summary.total_new_fills:,}</div>
            </div>
        </section>

        <h2 class="section-title">Suppliers</h2>
        <section class="suppliers-grid">
            {supplier_cards}
        </section>

        <section class="charts-section">
            <div class="chart-card">
                <h4>Coverage by Supplier</h4>
                <canvas id="coverageChart"></canvas>
            </div>
            <div class="chart-card">
                <h4>QC Rate by Supplier</h4>
                <canvas id="qcChart"></canvas>
            </div>
        </section>

        <h2 class="section-title">QC Issues Summary</h2>
        <section class="issues-section">
            {issues_table}
        </section>
    </div>

    <footer>
        <p>VWare Link Matcher v3.0 | Phase 4: Reporting Dashboard</p>
    </footer>

    <script>
        const chartData = {json.dumps(chart_data)};

        // Coverage Chart
        new Chart(document.getElementById('coverageChart'), {{
            type: 'bar',
            data: {{
                labels: chartData.suppliers.map(s => s.name),
                datasets: [{{
                    label: 'Coverage %',
                    data: chartData.suppliers.map(s => s.coverage),
                    backgroundColor: '#2563eb',
                    borderRadius: 4,
                }}]
            }},
            options: {{
                responsive: true,
                plugins: {{
                    legend: {{ display: false }}
                }},
                scales: {{
                    y: {{
                        beginAtZero: true,
                        max: 100
                    }}
                }}
            }}
        }});

        // QC Rate Chart
        new Chart(document.getElementById('qcChart'), {{
            type: 'bar',
            data: {{
                labels: chartData.suppliers.map(s => s.name),
                datasets: [{{
                    label: 'QC Rate %',
                    data: chartData.suppliers.map(s => s.qc_rate),
                    backgroundColor: '#16a34a',
                    borderRadius: 4,
                }}]
            }},
            options: {{
                responsive: true,
                plugins: {{
                    legend: {{ display: false }}
                }},
                scales: {{
                    y: {{
                        beginAtZero: true,
                        max: 100
                    }}
                }}
            }}
        }});
    </script>
</body>
</html>'''

        return html

    def _render_supplier_cards(self, suppliers: List[SupplierStats]) -> str:
        """Render supplier cards HTML"""
        cards = []

        for s in sorted(suppliers, key=lambda x: x.coverage_pct, reverse=True):
            card = f'''
            <div class="supplier-card">
                <h4>{s.name}</h4>
                <div class="metrics">
                    <div class="metric">
                        <div class="label">Coverage</div>
                        <div class="val">{s.coverage_pct}%</div>
                    </div>
                    <div class="metric">
                        <div class="label">QC Rate</div>
                        <div class="val">{s.qc_rate}%</div>
                    </div>
                    <div class="metric">
                        <div class="label">New Fills</div>
                        <div class="val">{s.new_matches:,}</div>
                    </div>
                    <div class="metric">
                        <div class="label">Avg Score</div>
                        <div class="val">{s.avg_score}</div>
                    </div>
                </div>
                <div class="progress-bar">
                    <div class="fill" style="width: {s.coverage_pct}%"></div>
                </div>
            </div>'''
            cards.append(card)

        return '\n'.join(cards)

    def _render_issues_table(self, issues_summary: Dict[str, int]) -> str:
        """Render issues table HTML"""
        if not issues_summary:
            return '<p>No QC issues recorded.</p>'

        total = sum(issues_summary.values())
        rows = []

        for issue_type, count in sorted(issues_summary.items(), key=lambda x: x[1], reverse=True):
            pct = round((count / total) * 100, 1) if total > 0 else 0
            severity = self._get_issue_severity(issue_type)
            rows.append(f'''
            <tr>
                <td><span class="badge badge-{severity}">{issue_type}</span></td>
                <td>{count:,}</td>
                <td>{pct}%</td>
            </tr>''')

        return f'''
        <table>
            <thead>
                <tr>
                    <th>Issue Type</th>
                    <th>Count</th>
                    <th>Percentage</th>
                </tr>
            </thead>
            <tbody>
                {''.join(rows)}
            </tbody>
        </table>'''

    def _generate_chart_data(
        self,
        summary: ReportSummary,
        trends: Dict[str, List[dict]]
    ) -> dict:
        """Generate data for charts"""
        return {
            'suppliers': [
                {
                    'key': s.supplier,
                    'name': s.name,
                    'coverage': s.coverage_pct,
                    'qc_rate': s.qc_rate,
                    'new_fills': s.new_matches,
                }
                for s in summary.suppliers
            ],
            'issues': [
                {'type': k, 'count': v}
                for k, v in summary.issues_summary.items()
            ],
            'trends': trends,
        }

    def _get_coverage_class(self, pct: float) -> str:
        """Get CSS class for coverage percentage"""
        if pct >= 80:
            return 'success'
        elif pct >= 50:
            return 'warning'
        else:
            return 'danger'

    def _get_qc_class(self, pct: float) -> str:
        """Get CSS class for QC rate"""
        if pct >= 95:
            return 'success'
        elif pct >= 80:
            return 'warning'
        else:
            return 'danger'

    def _get_issue_severity(self, issue_type: str) -> str:
        """Get severity class for issue type"""
        error_types = ['brand_mismatch', 'storage_conflict', 'ram_conflict', 'duplicate']
        warning_types = ['low_confidence', 'category_mismatch']

        issue_lower = issue_type.lower()
        for t in error_types:
            if t in issue_lower:
                return 'error'
        for t in warning_types:
            if t in issue_lower:
                return 'warning'
        return 'info'

    def build_supplier_dashboard(
        self,
        supplier: str,
        stats: SupplierStats,
        trends: List[dict] = None,
        output_path: Path = None
    ) -> Path:
        """
        Build dashboard for a single supplier.

        Args:
            supplier: Supplier key
            stats: SupplierStats for the supplier
            trends: Optional historical trends
            output_path: Path for output file

        Returns:
            Path to generated HTML file
        """
        if output_path is None:
            output_path = self.output_dir / f'{supplier}_dashboard.html'

        output_path = Path(output_path)
        output_path.parent.mkdir(parents=True, exist_ok=True)

        html = self._render_supplier_dashboard(stats, trends or [])

        with open(output_path, 'w', encoding='utf-8') as f:
            f.write(html)

        return output_path

    def _render_supplier_dashboard(
        self,
        stats: SupplierStats,
        trends: List[dict]
    ) -> str:
        """Render supplier-specific dashboard"""
        return f'''<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>{stats.name} - Link Matcher Report</title>
    <style>
        body {{ font-family: -apple-system, sans-serif; margin: 40px; background: #f8fafc; }}
        .card {{ background: white; border-radius: 12px; padding: 24px; margin-bottom: 20px; box-shadow: 0 1px 3px rgba(0,0,0,0.1); }}
        h1 {{ color: #1e293b; }}
        .metrics {{ display: grid; grid-template-columns: repeat(4, 1fr); gap: 20px; }}
        .metric {{ text-align: center; }}
        .metric .value {{ font-size: 2rem; font-weight: 700; color: #2563eb; }}
        .metric .label {{ color: #64748b; font-size: 0.85rem; }}
    </style>
</head>
<body>
    <h1>{stats.name} Report</h1>
    <p>Generated: {stats.last_run}</p>

    <div class="card">
        <div class="metrics">
            <div class="metric">
                <div class="value">{stats.total_rows:,}</div>
                <div class="label">Total Rows</div>
            </div>
            <div class="metric">
                <div class="value">{stats.coverage_pct}%</div>
                <div class="label">Coverage</div>
            </div>
            <div class="metric">
                <div class="value">{stats.qc_rate}%</div>
                <div class="label">QC Rate</div>
            </div>
            <div class="metric">
                <div class="value">{stats.new_matches:,}</div>
                <div class="label">New Matches</div>
            </div>
        </div>
    </div>

    <div class="card">
        <h3>Confidence Breakdown</h3>
        <p>High: {stats.high_confidence} | Medium: {stats.medium_confidence} | Low: {stats.low_confidence}</p>
    </div>

    <div class="card">
        <h3>Statistics</h3>
        <p>Already Filled: {stats.already_filled:,}</p>
        <p>No Match: {stats.no_match:,}</p>
        <p>Average Score: {stats.avg_score}</p>
    </div>
</body>
</html>'''
