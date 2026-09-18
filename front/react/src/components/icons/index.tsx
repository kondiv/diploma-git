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
          <stop offset="0%" stopColor="#8B5CF6" />
          <stop offset="100%" stopColor="#3B82F6" />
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
  stroke = brandGradientUrl,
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
