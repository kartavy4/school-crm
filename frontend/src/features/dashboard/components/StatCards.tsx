import { Card, Statistic } from 'antd';

export interface DashboardStat {
  title: string;
  value: number;
  tone?: 'danger' | 'warning';
}

// One row of counters. The tones only mark an urgent number, the access rules stay on the server.
// The counters are placed in a grid: every card of a row has the same height and the row keeps
// a single card from staying alone on a wide screen.
export function StatCards({ items }: { items: DashboardStat[] }) {
  return <div className="dashboard-stats">
    {items.map(item => <Card size="small" key={item.title}>
      <Statistic title={item.title} value={item.value}
        styles={{ content: item.tone === 'danger' ? { color: '#cf1322' } : item.tone === 'warning' ? { color: '#d46b08' } : undefined }} />
    </Card>)}
  </div>;
}
