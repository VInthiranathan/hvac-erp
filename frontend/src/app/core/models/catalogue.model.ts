/** A product type for the Admin, with how many service items it classifies (`ProductTypeAdminDto`). */
export interface ProductTypeAdmin {
  id: number;
  name: string;
  description?: string | null;
  serviceItems: number;
}

/** A price list for the Admin: figures, the discount ladder in order, products using it (`PriceListAdminDto`). */
export interface PriceListAdmin {
  id: number;
  description: string;
  vat: number;
  markup: number;
  initialDiscount: number;
  transportFee: number;
  wasteDisposalFee: number;
  depositFee: number;
  coversExternalCode: boolean;
  discountTiers: number[];
  products: number;
}
