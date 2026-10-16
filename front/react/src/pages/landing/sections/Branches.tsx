import type { CSSProperties } from 'react';
import { BranchIcon, CheckIcon, ColumnsIcon, MergeIcon, PipelineIcon } from '../../../components/icons';
import { brandGradientUrl, softGlowUrl } from '../../../components/icons/constants';
import { Container } from '../../../components/ui/Container';
import { GradientRule } from '../../../components/ui/GradientRule';
import { Pill } from '../../../components/ui/Pill';
import { Reveal } from '../../../components/ui/Reveal';
import { SectionHeading } from '../../../components/ui/SectionHeading';
import { branches } from '../content';
import styles from './Branches.module.css';

const perkIcons = {
  branch: BranchIcon,
  columns: ColumnsIcon,
  merge: MergeIcon,
  pipeline: PipelineIcon,
} as const;

/** Узлы графа в порядке «появления» слева направо — задаёт задержку анимации. */
const COMMITS = [
  { cx: 20, cy: 150, fill: '#8B93BE' },
  { cx: 160, cy: 150, fill: '#8B93BE' },
  { cx: 210, cy: 64, fill: '#8B5CF6' },
  { cx: 260, cy: 150, fill: '#8B93BE' },
  { cx: 310, cy: 214, fill: '#3B82F6' },
  { cx: 350, cy: 64, fill: '#8B5CF6' },
  { cx: 400, cy: 150, fill: '#8B5CF6' },
  { cx: 440, cy: 214, fill: '#3B82F6' },
  { cx: 500, cy: 150, fill: '#3B82F6' },
  { cx: 610, cy: 150, fill: brandGradientUrl, r: 7 },
] as const;

function BranchGraph() {
  const { graph } = branches;
  return (
    <svg className={styles.graph} viewBox="0 0 640 260" role="img" aria-label="Схема веток документа">
      <path className={styles.lineMain} d="M20,150 H610" stroke="#454A6B" strokeWidth="2.5" fill="none" />
      <path
        className={styles.lineBranch}
        d="M160,150 C182,150 182,64 210,64 L350,64 C378,64 378,150 400,150"
        stroke={brandGradientUrl}
        strokeWidth="3"
        fill="none"
        filter={softGlowUrl}
      />
      <path
        className={styles.lineReview}
        d="M260,150 C282,150 282,214 310,214 L440,214 C468,214 468,150 500,150"
        stroke="#3B82F6"
        strokeWidth="2.5"
        fill="none"
        opacity="0.85"
      />

      {COMMITS.map((commit, index) => (
        <circle
          key={`${commit.cx}-${commit.cy}`}
          className={styles.commit}
          style={{ '--i': index } as CSSProperties}
          cx={commit.cx}
          cy={commit.cy}
          r={'r' in commit ? commit.r : 6}
          fill={commit.fill}
        />
      ))}

      <text
        className={styles.label}
        x="20"
        y="176"
        fill="#AEB2CC"
        fontSize="12.5"
        fontFamily="Manrope, sans-serif"
      >
        {graph.main}
      </text>
      <text
        className={styles.label}
        x="210"
        y="42"
        fill="#C9B6FB"
        fontSize="12.5"
        fontFamily="Manrope, sans-serif"
      >
        {graph.branch}
      </text>
      <text
        className={styles.label}
        x="310"
        y="240"
        fill="#9DC0FB"
        fontSize="12.5"
        fontFamily="Manrope, sans-serif"
      >
        {graph.review}
      </text>
      <text
        className={styles.label}
        x="520"
        y="176"
        fill="#E6E7F5"
        fontSize="12.5"
        fontFamily="Manrope, sans-serif"
      >
        {graph.merged}
      </text>
    </svg>
  );
}

export function Branches() {
  const { pipeline } = branches;
  return (
    <section id="branches" className={`${styles.section} dot-dark`}>
      <GradientRule />
      <div className={styles.glowLeft} aria-hidden="true" />
      <div className={styles.glowRight} aria-hidden="true" />
      <Container maxWidth={1080} className={styles.inner}>
        <Reveal>
          <SectionHeading
            eyebrow={branches.eyebrow}
            title={branches.title}
            description={branches.description}
            onDark
            maxWidth={640}
            marginBottom={20}
            titleSize={38}
          />
        </Reveal>

        <Reveal variant="none" className={styles.graphWrap}>
          <BranchGraph />
        </Reveal>

        <Reveal variant="scale" className={styles.pipeline}>
          <div className={styles.pipelineHeader}>
            <div className={styles.pipelineTitle}>
              <BranchIcon size={19} />
              <span>{pipeline.title}</span>
            </div>
            <Pill variant="success" className={styles.status}>
              <span className={styles.statusDot} aria-hidden="true" />
              {pipeline.status}
            </Pill>
          </div>
          <ul className={styles.jobs}>
            {pipeline.jobs.map((job, index) => (
              <li key={job.name} className={styles.job} style={{ '--i': index } as CSSProperties}>
                <span className={styles.jobCheck}>
                  <CheckIcon size={18} stroke="var(--success)" strokeWidth={2.2} />
                </span>
                <span className={styles.jobName}>{job.name}</span>
                <span className={styles.jobDuration}>{job.duration}</span>
              </li>
            ))}
          </ul>
          <p className={styles.pipelineNote}>{pipeline.note}</p>
        </Reveal>

        <ul className={styles.perks}>
          {branches.perks.map((perk, index) => {
            const Icon = perkIcons[perk.icon];
            return (
              <Reveal as="li" key={perk.label} delay={index * 100} className={styles.perk}>
                <Icon size={18} />
                <span>{perk.label}</span>
              </Reveal>
            );
          })}
        </ul>
      </Container>
    </section>
  );
}
