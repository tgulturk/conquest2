/** What a section shows when it has nothing to list: a dimmed picture over the sentence that says so. */
export default function Empty({ icon, text }: { icon?: string; text: string }) {
  return (
    <div className="empty-state">
      {icon && <img src={`/assets/panel/icon-${icon}.webp`} alt="" />}
      <p>{text}</p>
    </div>
  )
}
