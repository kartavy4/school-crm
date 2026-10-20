import { BrowserRouter, Route, Routes } from 'react-router-dom';
import { AppLayout } from '../layouts/AppLayout';
import { HomePage } from '../../pages/HomePage';
import { PlaceholderPage } from '../../pages/PlaceholderPage';
import { NotFoundPage } from '../../pages/NotFoundPage';

export function AppRouter() {
  return (
    <BrowserRouter>
      <Routes>
        <Route element={<AppLayout />}>
          <Route index element={<HomePage />} />
          <Route path="tickets" element={<PlaceholderPage title="Заявки" description="Приём и обработка технических обращений сотрудников школы." />} />
          <Route path="equipment" element={<PlaceholderPage title="Оборудование" description="Учёт, поиск и история обслуживания школьного IT-оборудования." />} />
          <Route path="classrooms" element={<PlaceholderPage title="Кабинеты" description="Кабинеты и расположение оборудования в школе." />} />
          <Route path="tasks" element={<PlaceholderPage title="Поручения" description="Задания руководителя, приоритеты и сроки выполнения." />} />
          <Route path="*" element={<NotFoundPage />} />
        </Route>
      </Routes>
    </BrowserRouter>
  );
}
