// Unikalny identyfikator: testy biegną równolegle na tej samej bazie, a baza nie jest czyszczona.
export const uniqueNumber = (prefix = 'EW') =>
  `${prefix}-${Date.now()}-${Math.floor(Math.random() * 10000)}`;
