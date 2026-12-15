import type { ChatMessage } from '../lib/types';
import { CheckIcon } from './icons';

function Caption({ text }: { text?: string }) {
  if (!text) return null;
  return (
    <>
      <br />
      <span>{text}</span>
    </>
  );
}

function MessageContent({ message, botId }: { message: ChatMessage; botId: number }) {
  if (message.content_type === 'text') return message.content;

  const fileUrl = `/api/files/${botId}/${message.content}`;
  switch (message.content_type) {
    case 'photo':
      return (
        <>
          <a href={fileUrl} target="_blank">
            <img
              src={fileUrl}
              alt="Photo"
              style={{ maxWidth: '100%', borderRadius: 8, marginBottom: 5, cursor: 'pointer' }}
            />
          </a>
          <Caption text={message.caption} />
        </>
      );
    case 'video':
      return (
        <>
          <video src={fileUrl} controls style={{ maxWidth: '100%', borderRadius: 8, marginBottom: 5 }} />
          <Caption text={message.caption} />
        </>
      );
    case 'voice':
    case 'audio':
      return <audio src={fileUrl} controls style={{ maxWidth: '100%' }} />;
    default:
      return (
        <a
          href={fileUrl}
          target="_blank"
          className="file-link"
          style={{ color: 'inherit', textDecoration: 'underline' }}
        >
          {`📎 ${message.content_type} (Yuklab olish)`}
        </a>
      );
  }
}

/** Yozishmadagi bitta xabar. */
export function MessageView({ message, botId }: { message: ChatMessage; botId: number }) {
  const time = new Date(message.created_at + 'Z').toLocaleTimeString('uz', {
    hour: '2-digit',
    minute: '2-digit',
  });

  return (
    <div className={`message ${message.direction}`}>
      <div className="message-bubble">
        <MessageContent message={message} botId={botId} />
      </div>
      <div className="message-meta">
        <span>{time}</span>
        {message.direction === 'outgoing' && <CheckIcon size={12} />}
      </div>
    </div>
  );
}
