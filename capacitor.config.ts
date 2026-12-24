import type { CapacitorConfig } from '@capacitor/cli';

const config: CapacitorConfig = {
  appId: 'com.pizzatechies.topcorner',
  appName: 'Swerve FC',
  webDir: 'dist',
  backgroundColor: '#070b1c',
  android: { backgroundColor: '#070b1c' },
  plugins: {
    // The launch screen (Pizza Technologies logo, "Powered by Pizza Technologies") stays until the
    // game's own splash is ready to take over (src/main.ts), and never longer than 3 seconds.
    SplashScreen: {
      launchShowDuration: 3000,
      launchAutoHide: true,
      launchFadeOutDuration: 250,
      backgroundColor: '#070b1c',
      showSpinner: false,
      androidScaleType: 'CENTER_CROP',
      splashFullScreen: true,
      splashImmersive: true,
    },
  },
};

export default config;
