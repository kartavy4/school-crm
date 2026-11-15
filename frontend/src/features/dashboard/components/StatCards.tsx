import { Card, Col, Row, Statistic } from 'antd';

export interface DashboardStat {
  title: string;
  value: number;
  tone?: 'danger' | 'warning';
}

// One row of counters. The tones only mark an urgent number, the access rules stay on the server.
export function StatCards({ items }: { items: DashboardStat[] }) {
  return <Row gutter={[16, 16]}>
    {items.map(item => <Col xs={12} sm={8} md={6} xl={4} key={item.title}>
      <Card size="small">
        <Statistic title={item.title} value={item.value}
          styles={{ content: item.tone === 'danger' ? { color: '#cf1322' } : item.tone === 'warning' ? { color: '#d46b08' } : undefined }} />
      </Card>
    </Col>)}
  </Row>;
}
