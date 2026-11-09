import type { ReactNode, SVGProps } from 'react';
import { BRAND_GRADIENT_ID, SOFT_GLOW_ID, brandGradientUrl } from './constants';

/**
 * Скрытый SVG с градиентом и фильтром свечения.
 * Рендерится один раз на странице, чтобы иконки могли ссылаться на `url(#bGrad)`.
 */
export function SvgDefs() {
  return (
    <svg width="0" height="0" style={{ position: 'absolute' }} aria-hidden="true">
      <defs>
        <linearGradient id={BRAND_GRADIENT_ID} x1="0%" y1="0%" x2="100%" y2="100%">
          <stop offset="0%" stopColor="#287363" />
          <stop offset="100%" stopColor="#538477" />
        </linearGradient>
        <filter id={SOFT_GLOW_ID} x="-50%" y="-50%" width="200%" height="200%">
          <feGaussianBlur stdDeviation="3.2" result="blur" />
          <feMerge>
            <feMergeNode in="blur" />
            <feMergeNode in="SourceGraphic" />
          </feMerge>
        </filter>
      </defs>
    </svg>
  );
}

export interface IconProps extends Omit<SVGProps<SVGSVGElement>, 'stroke'> {
  /** Размер в пикселях (ширина и высота). */
  size?: number;
  /** Цвет обводки; по умолчанию — фирменный градиент. */
  stroke?: string;
  strokeWidth?: number;
}

interface IconBaseProps extends IconProps {
  children: ReactNode;
}

function IconBase({
  size = 18,
  stroke = `var(--brand-icon-paint, ${brandGradientUrl})`,
  strokeWidth = 2,
  children,
  ...rest
}: IconBaseProps) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke={stroke}
      strokeWidth={strokeWidth}
      strokeLinecap="round"
      strokeLinejoin="round"
      aria-hidden="true"
      {...rest}
    >
      {children}
    </svg>
  );
}

export function CheckIcon(props: IconProps) {
  return (
    <IconBase {...props}>
      <path d="M5 13l4 4L19 7" />
    </IconBase>
  );
}

export function CrossIcon(props: IconProps) {
  return (
    <IconBase {...props}>
      <path d="M6 6l12 12M18 6L6 18" />
    </IconBase>
  );
}

export function ArrowRightIcon(props: IconProps) {
  return (
    <IconBase {...props}>
      <path d="M5 12h14M13 6l6 6-6 6" />
    </IconBase>
  );
}

export function ChevronDownIcon(props: IconProps) {
  return (
    <IconBase {...props}>
      <path d="M6 9l6 6 6-6" />
    </IconBase>
  );
}

export function DocumentIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.9} {...props}>
      <path d="M7 3h7l4 4v14H7z" />
      <path d="M14 3v4h4" />
    </IconBase>
  );
}

export function ExportIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <path d="M7 3h7l4 4v14H7z" />
      <path d="M14 3v4h4" />
      <path d="M12 12v5M9.5 14.5L12 17l2.5-2.5" />
    </IconBase>
  );
}

export function BranchIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.9} {...props}>
      <line x1="6" y1="3" x2="6" y2="15" />
      <circle cx="18" cy="6" r="2.6" />
      <circle cx="6" cy="18" r="2.6" />
      <path d="M18 8.6a7 7 0 0 1-7 7" />
    </IconBase>
  );
}

export function GraduationIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <path d="M12 4l10 4.5L12 13 2 8.5z" />
      <path d="M6 10.5v4.5c0 1.5 2.7 3 6 3s6-1.5 6-3v-4.5" />
    </IconBase>
  );
}

export function PeopleIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <circle cx="9" cy="9" r="3" />
      <circle cx="17" cy="10" r="2.5" />
      <path d="M3.5 19c0-3 2.5-5 5.5-5s5.5 2 5.5 5" />
      <path d="M15 14.2c2.2.3 4 2 4 4.8" />
    </IconBase>
  );
}

export function ColumnsIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.9} {...props}>
      <rect x="4" y="4" width="7" height="16" rx="1.5" />
      <rect x="13" y="4" width="7" height="16" rx="1.5" />
    </IconBase>
  );
}

export function MergeIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.9} {...props}>
      <circle cx="6" cy="6" r="2.6" />
      <circle cx="6" cy="18" r="2.6" />
      <circle cx="18" cy="12" r="2.6" />
      <path d="M6 8.6V15.4" />
      <path d="M8.5 6.7L15.6 10.6" />
      <path d="M8.5 17.3L15.6 13.4" />
    </IconBase>
  );
}

export function PipelineIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.9} {...props}>
      <path d="M3.5 7h5M15.5 7h5M3.5 17h5M15.5 17h5" />
      <circle cx="12" cy="7" r="2.4" />
      <circle cx="12" cy="17" r="2.4" />
    </IconBase>
  );
}

export function ListIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <path d="M8 6h12M8 12h12M8 18h12" />
      <circle cx="4" cy="6" r="1.3" />
      <circle cx="4" cy="12" r="1.3" />
      <circle cx="4" cy="18" r="1.3" />
    </IconBase>
  );
}

export function ClockIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <circle cx="12" cy="12" r="8.5" />
      <path d="M12 7.5V12l3 2" />
    </IconBase>
  );
}

// ---------- Иконки приложения ----------

export function BellIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M6 8a6 6 0 1 1 12 0c0 7 3 9 3 9H3s3-2 3-9" />
      <path d="M10.3 21a1.94 1.94 0 0 0 3.4 0" />
    </IconBase>
  );
}

export function PlusIcon(props: IconProps) {
  return (
    <IconBase {...props}>
      <path d="M12 5v14M5 12h14" />
    </IconBase>
  );
}

export function SearchIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.9} {...props}>
      <circle cx="11" cy="11" r="7" />
      <path d="M20 20l-3.5-3.5" />
    </IconBase>
  );
}

export function FilePlusIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M7 3h7l4 4v14H7z" />
      <path d="M14 3v4h4" />
      <path d="M12.5 11v6M9.5 14h6" />
    </IconBase>
  );
}

export function UserIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <circle cx="12" cy="8" r="4" />
      <path d="M4 21c0-4 3.6-6.5 8-6.5s8 2.5 8 6.5" />
    </IconBase>
  );
}

export function LogoutIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M15 4h3a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2h-3" />
      <path d="M10 17l-5-5 5-5M5 12h11" />
    </IconBase>
  );
}

export function CommentIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M21 12a8 8 0 0 1-11.6 7.1L4 20.5l1.4-4.9A8 8 0 1 1 21 12z" />
    </IconBase>
  );
}

export function PenIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M4 20h4L19 9l-4-4L4 16z" />
      <path d="M13.5 6.5l4 4" />
    </IconBase>
  );
}

export function CopyIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <rect x="9" y="9" width="11" height="11" rx="2" />
      <path d="M5 15V6a2 2 0 0 1 2-2h9" />
    </IconBase>
  );
}

export function TrashIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M4 7h16M10 11v6M14 11v6" />
      <path d="M6 7l1 13h10l1-13M9 7V4h6v3" />
    </IconBase>
  );
}

export function CrownIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M3 8l4.5 4L12 5l4.5 7L21 8l-2 11H5z" />
    </IconBase>
  );
}

export function SettingsIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M4 7h10M18 7h2M4 17h4M12 17h8" />
      <circle cx="16" cy="7" r="2" />
      <circle cx="10" cy="17" r="2" />
    </IconBase>
  );
}

export function ImageIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <rect x="3" y="4" width="18" height="16" rx="2.5" />
      <circle cx="9" cy="10" r="1.8" />
      <path d="M21 16l-5-5-9 9" />
    </IconBase>
  );
}

export function BookmarkIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M6 3h12v18l-6-4-6 4z" />
    </IconBase>
  );
}

export function NumberedListIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M10 6h11M10 12h11M10 18h11" />
      <path d="M4 5h1.5v4M4 9h3M4 14.5c.4-.6 1-.9 1.6-.9.8 0 1.4.5 1.4 1.2 0 1.2-3 1.8-3 3.2h3" />
    </IconBase>
  );
}

export function BulletListIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M9 6h12M9 12h12M9 18h12" />
      <circle cx="4.5" cy="6" r="1.2" />
      <circle cx="4.5" cy="12" r="1.2" />
      <circle cx="4.5" cy="18" r="1.2" />
    </IconBase>
  );
}

export function SendIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M21 3L10 14" />
      <path d="M21 3l-7 18-4-7-7-4z" />
    </IconBase>
  );
}

export function WandIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M4 20L15 9M13 7l4 4" />
      <path d="M18 3v3M16.5 4.5h3M20 9v2M19 10h2M10 3v2M9 4h2" />
    </IconBase>
  );
}

export function CommitIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.9} {...props}>
      <circle cx="12" cy="12" r="3.5" />
      <path d="M3 12h5.5M15.5 12H21" />
    </IconBase>
  );
}

export function UploadIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M12 16V4M7 9l5-5 5 5" />
      <path d="M4 16v3a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-3" />
    </IconBase>
  );
}

export function LinkIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <path d="M10 14a4.5 4.5 0 0 0 6.4 0l3-3a4.5 4.5 0 0 0-6.4-6.4l-1 1" />
      <path d="M14 10a4.5 4.5 0 0 0-6.4 0l-3 3a4.5 4.5 0 0 0 6.4 6.4l1-1" />
    </IconBase>
  );
}

export function TableIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <rect x="3.5" y="4.5" width="17" height="15" rx="1.5" />
      <path d="M3.5 9.5h17M3.5 14.5h17M9.5 9.5v10M15 9.5v10" />
    </IconBase>
  );
}

export function TocIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <path d="M4 6h11M4 12h9M8 18h7M19 6h1M19 12h1M19 18h1" />
    </IconBase>
  );
}

export function PageBreakIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <path d="M6 9V3.5h12V9M6 15v5.5h12V15M3 12h3M9 12h2M13 12h2M18 12h3" />
    </IconBase>
  );
}

export function OrientationIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.75} {...props}>
      <rect x="3.5" y="3.5" width="9" height="13" rx="1" />
      <rect x="8.5" y="11.5" width="12" height="9" rx="1" />
    </IconBase>
  );
}

export function CalendarIcon(props: IconProps) {
  return (
    <IconBase strokeWidth={1.8} {...props}>
      <rect x="3.5" y="5" width="17" height="15" rx="2.5" />
      <path d="M3.5 10h17M8 3v4M16 3v4" />
    </IconBase>
  );
}
