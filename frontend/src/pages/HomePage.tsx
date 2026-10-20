import { useQuery } from '@tanstack/react-query';
import { Alert, Badge, Button, Card, Col, Row, Space, Typography } from 'antd';
import { getApiStatus, getDatabaseStatus } from '../api/health';

export function HomePage() {
  const api = useQuery({ queryKey: ['health', 'live'], queryFn: getApiStatus });
  const database = useQuery({ queryKey: ['health', 'ready'], queryFn: getDatabaseStatus });
  const refreshing = api.isFetching || database.isFetching;

  return (
    <Space orientation="vertical" size={24} className="page-stack">
      <div className="page-heading">
        <div>
          <Typography.Text type="secondary">Главная</Typography.Text>
          <Typography.Title level={2}>Состояние системы</Typography.Title>
          <Typography.Paragraph type="secondary" className="page-description">
            Проверка доступности сервисов SchoolCRM в реальном времени.
          </Typography.Paragraph>
        </div>
        <Button loading={refreshing} onClick={() => {
          void api.refetch();
          void database.refetch();
        }}>Обновить</Button>
      </div>
      <Row gutter={[20, 20]}>
        <Col xs={24} md={12}>
          <Card title="API приложения">
            <Space orientation="vertical" size={12}>
              <Badge status={api.isPending ? 'processing' : api.isError ? 'error' : 'success'}
                text={api.isPending ? 'Проверяем соединение' : api.isError ? 'Недоступен' : 'Работает'} />
              <Typography.Text type="secondary">Доступность серверной части приложения.</Typography.Text>
            </Space>
          </Card>
        </Col>
        <Col xs={24} md={12}>
          <Card title="База данных PostgreSQL">
            <Space orientation="vertical" size={12}>
              <Badge status={database.isPending ? 'processing' : database.isError ? 'default'
                : database.data === 'healthy' ? 'success' : 'error'}
                text={database.isPending ? 'Проверяем соединение' : database.isError ? 'Состояние неизвестно'
                  : database.data === 'healthy' ? 'Подключена' : 'Нет соединения'} />
              <Typography.Text type="secondary">Результат проверки подключения через API.</Typography.Text>
            </Space>
          </Card>
        </Col>
      </Row>
      {(api.isError || database.isError || database.data === 'unhealthy') && (
        <Alert type="warning" showIcon title="Часть сервисов недоступна"
          description="Проверьте запуск приложения и базы данных, затем повторите проверку. Если API недоступен, состояние базы данных определить нельзя." />
      )}
      <Card className="foundation-note">
        <Typography.Title level={4}>Основа готовится к работе</Typography.Title>
        <Typography.Paragraph>
          Здесь будет рабочее пространство IT-специалиста: заявки, оборудование и поручения.
          Сейчас доступны навигация и проверка соединения с сервисами.
        </Typography.Paragraph>
        <Typography.Text type="secondary">Разделы меню пока содержат страницы-заглушки. Проверка статусов выполняется каждые 30 секунд.</Typography.Text>
      </Card>
    </Space>
  );
}
