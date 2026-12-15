import { useState } from 'react';
import { AppShell } from '../components/AppShell';
import { BotSelect } from '../components/BotSelect';
import { PlusIcon } from '../components/icons';
import { api } from '../lib/api';
import { useProtectedPage } from '../lib/auth';
import type { CannedResponse, Holiday, Operator, OperatorBotMapping } from '../lib/types';
import { useBots } from '../lib/useBots';
import { AddBotModal } from './settings/AddBotModal';
import { CannedSection } from './settings/CannedSection';
import { FaqSection } from './settings/FaqSection';
import { HolidaysSection } from './settings/HolidaysSection';
import { OperatorsSection } from './settings/OperatorsSection';
import { TwoFactorSection } from './settings/TwoFactorSection';

/** GET so'rovi; xatolik sahifaning qolgan qismini to'xtatmaydi. */
async function fetchOrNull<T>(url: string): Promise<T | null> {
  try {
    return await api.get<T>(url);
  } catch (error) {
    console.error(`${url} yuklanmadi`, error);
    return null;
  }
}

export function SettingsPage() {
  const { bots, currentBotId, loadBots, switchBot } = useBots();
  const [faqText, setFaqText] = useState('');
  const [holidays, setHolidays] = useState<Holiday[]>([]);
  const [cannedResponses, setCannedResponses] = useState<CannedResponse[]>([]);
  const [operators, setOperators] = useState<Operator[]>([]);
  const [mappings, setMappings] = useState<OperatorBotMapping[]>([]);
  const [has2fa, setHas2fa] = useState<boolean | null>(null);
  const [addBotOpen, setAddBotOpen] = useState(false);

  const loadFaq = async () => {
    const data = await fetchOrNull<{ faq_text: string }>('/api/settings/faq');
    if (data) setFaqText(data.faq_text || '');
  };

  const loadHolidays = async () => {
    const data = await fetchOrNull<{ holidays: Holiday[] }>('/api/settings/holidays');
    if (data) setHolidays(data.holidays || []);
  };

  const loadCannedResponses = async () => {
    const data = await fetchOrNull<{ responses: CannedResponse[] }>('/api/settings/canned-responses');
    if (data) setCannedResponses(data.responses || []);
  };

  const loadOperators = async () => {
    const data = await fetchOrNull<{ operators: Operator[] }>('/api/settings/operators');
    const mappingData = await fetchOrNull<{ mappings: OperatorBotMapping[] }>('/api/operator-bots');
    if (data?.operators) {
      setOperators(data.operators);
      setMappings(mappingData?.mappings || []);
    }
  };

  const user = useProtectedPage('Support Platform — Settings', async (currentUser) => {
    await loadBots();
    await loadFaq();
    await loadHolidays();
    await loadCannedResponses();
    setHas2fa(currentUser.has_2fa);
    if (currentUser.is_admin) await loadOperators();
  });

  // Admin bo'lmagan operatorga faqat 2FA bo'limi ko'rinadi
  const showAdminSections = user === null || user.is_admin;

  return (
    <>
      <AppShell user={user}>
        <div className="page-content">
          <div style={{ maxWidth: 900, margin: '0 auto', width: '100%' }}>
            <header
              style={{ marginBottom: 32, display: 'flex', justifyContent: 'space-between', alignItems: 'flex-end' }}
            >
              <div>
                <h1 style={{ marginBottom: 0 }}>Settings</h1>
                <p className="text-muted">Manage your platform configuration</p>
              </div>

              <div style={{ display: 'flex', gap: 12, alignItems: 'center' }}>
                <BotSelect
                  bots={bots}
                  value={currentBotId}
                  onChange={switchBot}
                  style={{ width: 'auto', minWidth: 160 }}
                />
                {showAdminSections && (
                  <button onClick={() => setAddBotOpen(true)} className="btn btn-primary">
                    <PlusIcon size={16} />
                    Add Bot
                  </button>
                )}
              </div>
            </header>

            {showAdminSections && (
              <>
                <FaqSection text={faqText} onChange={setFaqText} />
                <HolidaysSection holidays={holidays} reload={loadHolidays} />
                <CannedSection responses={cannedResponses} reload={loadCannedResponses} />
                <OperatorsSection operators={operators} mappings={mappings} bots={bots ?? []} reload={loadOperators} />
              </>
            )}
            <TwoFactorSection enabled={has2fa} onChange={setHas2fa} />
          </div>
        </div>
      </AppShell>

      <AddBotModal open={addBotOpen} onClose={() => setAddBotOpen(false)} reloadBots={loadBots} />
    </>
  );
}
