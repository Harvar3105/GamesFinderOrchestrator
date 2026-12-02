// Mirrors EDevice of the backend: a device the product runs on. PC means Windows.
// Consoles are split by generation, since a product may run on one generation only.
export enum eDevice {
  PC = 'PC',
  Mac = 'Mac',
  Linux = 'Linux',
  XboxOne = 'XboxOne',
  XboxSeriesS = 'XboxSeriesS',
  XboxSeriesX = 'XboxSeriesX',
  PlayStation4 = 'PlayStation4',
  PlayStation5 = 'PlayStation5',
  NintendoSwitch = 'NintendoSwitch',
  Other = 'Other',
}
