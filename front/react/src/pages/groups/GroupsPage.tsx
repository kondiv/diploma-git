import { useMemo, useState } from 'react';
import { Link } from 'react-router';
import { groupsApi } from '../../api/groups';
import { GROUP_MAX_MEMBERS, type GroupSummary, type UserGroupMembership } from '../../api/types';
import { usersApi } from '../../api/users';
import { useApiQuery } from '../../api/useApiQuery';
import { useCurrentUser } from '../../auth/currentUserContext';
import { AppButton } from '../../components/app/AppButton';
import { Badge } from '../../components/app/Badge';
import { Select, TextInput } from '../../components/app/Field';
import { PageHeader } from '../../components/app/PageHeader';
import { EmptyState, ErrorState, LoadingState } from '../../components/app/StateViews';
import { CrownIcon, PeopleIcon, PlusIcon, SearchIcon } from '../../components/icons';
import { formatDate, plural } from '../../utils/format';
import { useDebouncedValue } from '../../utils/useDebouncedValue';
import { ROLE_LABELS, ROLE_TONES, STATUS_LABELS } from './roles';
import styles from './GroupsPage.module.css';

// Максимум API; у пользователя обычно немного групп, поэтому фильтр по роли применяется на клиенте.
const PAGE_SIZE = 100;

type RoleFilter = 'all' | 'admin' | 'Manager' | 'Reviewer' | 'Member';

const FILTERS: { value: RoleFilter; label: string }[] = [
  { value: 'all', label: 'Все группы' },
  { value: 'admin', label: 'Я администратор' },
  { value: 'Manager', label: 'Я руководитель' },
  { value: 'Reviewer', label: 'Я проверяющий' },
  { value: 'Member', label: 'Я участник' },
];

function matchesFilter(membership: UserGroupMembership | undefined, filter: RoleFilter) {
  if (filter === 'all') return true;
  if (!membership) return false;
  if (filter === 'admin') return membership.isAdmin;
  return membership.role === filter;
}

function GroupCard({ group, membership }: { group: GroupSummary; membership?: UserGroupMembership }) {
  const status = STATUS_LABELS[group.status];
  const fill = Math.min(group.membersCount / GROUP_MAX_MEMBERS, 1);

  return (
    <Link to={`/app/groups/${group.id}`} className={styles.card}>
      <div className={styles.cardTop}>
        <h3 className={styles.cardTitle}>{group.name}</h3>
        <span className={styles.seats} aria-hidden="true">
          {Array.from({ length: GROUP_MAX_MEMBERS }, (_, index) => (
            <span key={index} className={index < group.membersCount ? styles.seatTaken : styles.seat} />
          ))}
        </span>
      </div>

      <div className={styles.badges}>
        {membership?.isAdmin && (
          <Badge tone="gradient">
            <CrownIcon size={12} stroke="#FFFFFF" /> Администратор
          </Badge>
        )}
        {membership && <Badge tone={ROLE_TONES[membership.role]}>{ROLE_LABELS[membership.role]}</Badge>}
        {status && <Badge tone="warning">{status}</Badge>}
      </div>

      <div className={styles.cardFooter}>
        <span className={styles.members}>
          <PeopleIcon size={16} stroke="currentColor" />
          {plural(group.membersCount, ['участник', 'участника', 'участников'])} из {GROUP_MAX_MEMBERS}
        </span>
        <span className={styles.date}>с {formatDate(group.createdAtUtc)}</span>
      </div>
      <span className={styles.progress} style={{ transform: `scaleX(${fill})` }} aria-hidden="true" />
    </Link>
  );
}

export function GroupsPage() {
  const { user } = useCurrentUser();
  const [search, setSearch] = useState('');
  const [filter, setFilter] = useState<RoleFilter>('all');
  const debouncedSearch = useDebouncedValue(search.trim());

  const groups = useApiQuery(
    (signal) => groupsApi.list({ search: debouncedSearch, page: 1, pageSize: PAGE_SIZE }, signal),
    [debouncedSearch],
  );
  // Роли текущего пользователя — одним запросом, без загрузки деталей каждой группы.
  const memberships = useApiQuery((signal) => usersApi.getGroups(user.id, signal), [user.id]);

  const membershipById = useMemo(
    () => new Map((memberships.data ?? []).map((item) => [item.groupId, item])),
    [memberships.data],
  );

  const visible = useMemo(
    () => (groups.data?.items ?? []).filter((group) => matchesFilter(membershipById.get(group.id), filter)),
    [groups.data, membershipById, filter],
  );

  const hasAnyGroups = (groups.data?.totalCount ?? 0) > 0 || debouncedSearch !== '';

  return (
    <>
      <PageHeader
        eyebrow="Совместная работа"
        title="Группы"
        description="Группы, в которых вы состоите. В бесплатной группе до пяти человек вместе с администратором."
        actions={
          <AppButton to="/app/groups/new" variant="primary" icon={<PlusIcon size={18} stroke="#FFFFFF" />}>
            Создать группу
          </AppButton>
        }
      />

      {hasAnyGroups && (
        <div className={styles.toolbar}>
          <label className={styles.filter}>
            <span className={styles.filterLabel}>Фильтр</span>
            <Select value={filter} onChange={(event) => setFilter(event.target.value as RoleFilter)}>
              {FILTERS.map((item) => (
                <option key={item.value} value={item.value}>
                  {item.label}
                </option>
              ))}
            </Select>
          </label>
          <label className={styles.search}>
            <SearchIcon size={18} stroke="var(--text-muted)" />
            <TextInput
              type="search"
              placeholder="Поиск по названию группы"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
              aria-label="Поиск по названию группы"
            />
          </label>
        </div>
      )}

      {groups.error ? (
        <ErrorState error={groups.error} onRetry={groups.reload} />
      ) : groups.isLoading && !groups.data ? (
        <LoadingState label="Загружаем группы…" />
      ) : !hasAnyGroups ? (
        <EmptyState
          icon={<PeopleIcon size={26} stroke="#FFFFFF" />}
          title="Вы пока не состоите ни в одной группе"
          description="Создайте группу и станьте её администратором — затем добавьте участников."
          action={
            <AppButton to="/app/groups/new" variant="primary">
              Создать группу
            </AppButton>
          }
        />
      ) : visible.length === 0 ? (
        <EmptyState
          title="Ничего не найдено"
          description={
            debouncedSearch ? `Нет групп с «${debouncedSearch}» в названии.` : 'Нет групп с выбранной ролью.'
          }
        />
      ) : (
        <>
          <div className={groups.isLoading ? `${styles.grid} ${styles.refreshing}` : styles.grid}>
            {visible.map((group) => (
              <GroupCard key={group.id} group={group} membership={membershipById.get(group.id)} />
            ))}
          </div>
          {(groups.data?.totalCount ?? 0) > PAGE_SIZE && (
            <p className={styles.more}>
              Показаны первые {PAGE_SIZE} групп из {groups.data?.totalCount}. Уточните поиск.
            </p>
          )}
        </>
      )}
    </>
  );
}
