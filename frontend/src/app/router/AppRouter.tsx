import { BrowserRouter, Route, Routes } from 'react-router-dom';
import { AppLayout } from '../layouts/AppLayout';
import { DashboardPage } from '../../features/dashboard/components/DashboardPage';
import { WorkTasksPage } from '../../features/tasks/components/WorkTasksPage';
import { NotFoundPage } from '../../pages/NotFoundPage';
import { AdminRoute, LoginRoute, ProtectedRoute } from '../../features/auth/components/AuthRoutes';
import { LoginPage } from '../../features/auth/components/LoginPage';
import { UsersPage } from '../../features/users/components/UsersPage';
import { EquipmentPage } from '../../features/equipment/components/EquipmentPage';
import { TicketsPage } from '../../features/tickets/components/TicketsPage';
import { ClassroomsPage } from '../../features/classrooms/components/ClassroomsPage';

export function AppRouter() {
  return (
    <BrowserRouter>
      <AppRoutes />
    </BrowserRouter>
  );
}

export function AppRoutes() {
  return (
    <Routes>
      <Route element={<LoginRoute />}>
        <Route path="login" element={<LoginPage />} />
      </Route>
      <Route element={<ProtectedRoute />}>
        <Route element={<AppLayout />}>
          <Route index element={<DashboardPage />} />
          <Route path="tickets" element={<TicketsPage />} />
          <Route path="tickets/:id" element={<TicketsPage />} />
          <Route path="equipment" element={<EquipmentPage />} />
          <Route path="classrooms" element={<ClassroomsPage />} />
          <Route path="tasks" element={<WorkTasksPage />} />
          <Route path="tasks/:id" element={<WorkTasksPage />} />
          <Route element={<AdminRoute />}>
            <Route path="users" element={<UsersPage />} />
          </Route>
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Route>
    </Routes>
  );
}
