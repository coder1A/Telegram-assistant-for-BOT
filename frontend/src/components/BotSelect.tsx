import type { CSSProperties } from 'react';
import type { Bot } from '../lib/types';

interface Props {
  bots: Bot[] | null;
  value: number;
  onChange: (botId: number) => void;
  style: CSSProperties;
}

/** Bot tanlash ro'yxati. */
export function BotSelect({ bots, value, onChange, style }: Props) {
  return (
    <select
      id="botSelect"
      className="input"
      style={style}
      value={value}
      onChange={(event) => onChange(parseInt(event.target.value, 10))}
    >
      {bots === null ? (
        <option value="1">Primary Bot</option>
      ) : (
        bots.map((bot) => (
          <option key={bot.id} value={bot.id}>{bot.name}</option>
        ))
      )}
    </select>
  );
}
