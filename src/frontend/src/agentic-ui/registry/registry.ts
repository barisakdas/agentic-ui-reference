import type { ActionRegistry } from '../dispatcher/dispatcher'
import { orderActions } from '../handlers/orderHandlers'
import { productActions } from '../handlers/productHandlers'

/** Everything the agent can do in this application. An action that is not listed here cannot run. */
export const actionRegistry: ActionRegistry = {
  ...orderActions,
  ...productActions,
}
