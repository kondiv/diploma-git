import { LegalProvider } from './features/legal-consent/LegalProvider';
import { LandingPage } from './pages/landing/LandingPage';

// Пока приложение состоит из одной страницы; маршрутизация появится вместе со следующими экранами.
export default function App() {
  return (
    <LegalProvider>
      <LandingPage />
    </LegalProvider>
  );
}
