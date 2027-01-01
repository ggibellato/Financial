import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { createBrowserRouter, createRoutesFromElements, Route, RouterProvider } from 'react-router-dom'
import './index.css'
import './styles/data-table.css'
import './styles/charts.css'
import './styles/bordered-section.css'
import App from './App'
import PageCrash from './components/PageCrash'
import { ALL_ROUTES } from './navigation/routes'
import RootRedirect from './pages/RootRedirect'

const router = createBrowserRouter(
  createRoutesFromElements(
    <Route path="/" element={<App />} errorElement={<PageCrash />}>
      <Route errorElement={<PageCrash hasMenu />}>
        <Route index element={<RootRedirect />} />
        {ALL_ROUTES.map(({ path, element }) => (
          <Route key={path} path={path} element={element} />
        ))}
        <Route path="*" element={<div>Page not found.</div>} />
      </Route>
    </Route>,
  ),
)

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <RouterProvider router={router} />
  </StrictMode>,
)
