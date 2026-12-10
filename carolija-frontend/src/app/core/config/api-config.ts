/**
 * Adresa API-ja. Za lokalni razvoj se moze prepisati u konzoli browsera:
 *   localStorage.setItem('carolija.api', 'http://localhost:7200')
 */
const override = typeof localStorage !== 'undefined' ? localStorage.getItem('carolija.api') : null;

export const apiBaseUrl = override || 'https://carolija.onrender.com';

/** Link na Facebook stranicu rasadnika (ostaviti prazno ako ne postoji). */
export const facebookUrl = '';
