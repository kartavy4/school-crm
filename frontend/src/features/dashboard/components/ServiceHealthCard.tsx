import { useQuery } from '@tanstack/react-query';
import { Badge, Card, Space, Typography } from 'antd';
import { getApiStatus, getDatabaseStatus } from '../../../api/health';

// The technical state stays a quiet footnote of the working panel.
export function ServiceHealthCard() {
  const api = useQuery({ queryKey: ['health', 'live'], queryFn: getApiStatus });
  const database = useQuery({ queryKey: ['health', 'ready'], queryFn: getDatabaseStatus });
  const apiState = api.isPending ? 'processing' : api.isError ? 'error' : 'success';
  const databaseState = database.isPending ? 'processing' : database.isError ? 'default'
    : database.data === 'healthy' ? 'success' : 'error';
  return <Card size="small" title="Состояние сервисов" className="dashboard-health">
    <Space wrap size={24}>
      <Badge status={apiState} text={api.isPending ? 'API: проверяем' : api.isError ? 'API: недоступен' : 'API: работает'} />
      <Badge status={databaseState} text={database.isPending ? 'База данных: проверяем'
        : database.isError ? 'База данных: состояние неизвестно'
          : database.data === 'healthy' ? 'База данных: подключена' : 'База данных: недоступна'} />
      <Typography.Text type="secondary">Служебная проверка соединений.</Typography.Text>
    </Space>
  </Card>;
}
