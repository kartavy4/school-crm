import { Alert, Button, Result, Space, Spin, Typography } from 'antd';
import { Navigate, Outlet, useLocation } from 'react-router-dom';
import { authErrorMessage } from '../api/errors';
import { useCurrentUser } from '../hooks/useCurrentUser';
import { safeReturnPath } from '../safeReturnPath';
import { RequiredPasswordChangePage } from './RequiredPasswordChangePage';

function SessionStatus({ session }: { session: ReturnType<typeof useCurrentUser> }) {
  return (
    <main className="session-screen" aria-live="polite">
      {session.isPending ? <Space orientation="vertical" align="center" size={20}>
        <Spin size="large" />
        <Typography.Text>Проверяем сессию…</Typography.Text>
      </Space> : <Alert type="error" showIcon title="Не удалось проверить сессию"
        description={authErrorMessage(session.error, 'session')}
        action={<Button loading={session.isFetching} onClick={() => void session.refetch()}>Повторить</Button>} />}
    </main>
  );
}

export function ProtectedRoute() {
  const session = useCurrentUser();
  const location = useLocation();
  if (session.isPending || session.isError) return <SessionStatus session={session} />;
  if (!session.data) return <Navigate to="/login" replace state={{ from: location.pathname + location.search + location.hash }} />;
  if (session.data.mustChangePassword) return <RequiredPasswordChangePage />;
  return <Outlet />;
}

export function LoginRoute() {
  const session = useCurrentUser();
  const location = useLocation();
  if (session.isPending || session.isError) return <SessionStatus session={session} />;
  if (session.data?.mustChangePassword) return <RequiredPasswordChangePage />;
  if (session.data) return <Navigate to={safeReturnPath(location.state?.from)} replace />;
  return <Outlet />;
}

// Nested beneath ProtectedRoute so session checking and required password change take priority.
export function AdminRoute() {
  const session = useCurrentUser();
  if (!session.data?.roles.includes('Admin')) return <Result status="403" title="Доступ запрещён"
    subTitle="Управление сотрудниками доступно только IT-администратору." />;
  return <Outlet key={session.data.id} />;
}
