import { Card, Empty, Typography } from 'antd';

export function PlaceholderPage({ title, description }: { title: string; description: string }) {
  return (
    <div>
      <Typography.Title level={2}>{title}</Typography.Title>
      <Typography.Paragraph type="secondary">{description}</Typography.Paragraph>
      <Card className="placeholder-card">
        <Empty description={<><Typography.Paragraph>Раздел будет реализован позднее.</Typography.Paragraph>
          <Typography.Text type="secondary">Доступны вход в систему и навигация.</Typography.Text></>} />
      </Card>
    </div>
  );
}
