/**
 * The parts of the product a deployment can switch off (the API's `AppModules`, configured with
 * `Modules:Disabled`). A switched-off module leaves the navigation, the settings and the forms, and
 * its endpoints answer 404. The core — clients, quotes, repairs, installations — is always on.
 */
export type AppModule = 'Erp' | 'FGas';

/** Every switchable module: what is on when the API does not say (an API that predates switches). */
export const APP_MODULES: readonly AppModule[] = ['Erp', 'FGas'];
