import { SvgDefs } from '../../components/icons';
import { Audience } from './sections/Audience';
import { Branches } from './sections/Branches';
import { Comparison } from './sections/Comparison';
import { Faq } from './sections/Faq';
import { Features } from './sections/Features';
import { FinalCta } from './sections/FinalCta';
import { Footer } from './sections/Footer';
import { Header } from './sections/Header';
import { Hero } from './sections/Hero';
import { HowItWorks } from './sections/HowItWorks';

export function LandingPage() {
  return (
    <>
      <SvgDefs />
      <Header />
      <main>
        <Hero />
        <Audience />
        <HowItWorks />
        <Branches />
        <Features />
        <Comparison />
        <Faq />
        <FinalCta />
      </main>
      <Footer />
    </>
  );
}
