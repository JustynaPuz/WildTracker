import { Link } from 'react-router-dom';
export default function NotFoundPage() {
    return (<div>
      <h1 style={{ color: '#34d399' }}>Page not found</h1>
      <Link to="/dashboard" style={{ color: '#34d399' }}>Go to dashboard</Link>
    </div>);
}
