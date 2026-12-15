export const itemPolicy = [
  'Send and carry only lawful items permitted by the airline and by the origin, transit and destination countries. Describe each item and its quantity accurately.',
  'Before agreeing, the traveller should inspect the contents with the sender. If the contents do not match the list, a package cannot be inspected, or either person is unsure whether an item is allowed, do not proceed.',
  'CarryBridge connects senders and travellers. It does not inspect, approve, insure or guarantee delivery of items. The parties are responsible for their arrangements and for resolving disputes about the items or handover. This notice does not exclude responsibility that cannot lawfully be excluded.'
];
export function acknowledgeItems(action:string) {
  return window.confirm([action, ...itemPolicy, 'Select OK to acknowledge and continue, or Cancel to go back without making a change.'].join('\n\n'));
}
