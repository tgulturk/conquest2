import { getNews } from './api/client'
import { tr } from './i18n/tr'
import { useData } from './useData'

/** Shows nothing when there is no news, or when it cannot be fetched: signing in matters more. */
export default function News() {
  const news = useData(getNews, 'news', undefined).data
  if (!news?.length) return null

  return (
    <aside>
      <h2>{tr.news}</h2>
      {news.map((item) => (
        <p key={item.id} className="body">
          <small>{new Date(item.date).toLocaleDateString('tr-TR')}</small> {item.text}
        </p>
      ))}
    </aside>
  )
}
