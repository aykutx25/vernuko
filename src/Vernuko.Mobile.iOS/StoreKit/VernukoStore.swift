// StoreKit 2 for the .NET app. StoreKit 2 exists only as a Swift interface, so .NET cannot bind it; this file is
// compiled into a static library (tools/ios-storekit-shim.sh) and linked into the app. The C# side
// (StoreKitPurchases.cs) calls the C functions below.
//
// Every request runs in a Swift task and its answer is kept as JSON until the app reads it with
// vernuko_store_poll: no callbacks into .NET, so nothing here depends on how the .NET runtime runs its code.
//
// StoreKit checks Apple's signature on every transaction itself (VerificationResult); only verified ones count.
// Nothing is sent anywhere by this file.

import Foundation
import StoreKit

/// Answers waiting to be read, the products StoreKit returned, and a counter of what the App Store reported by itself.
private final class Shared: @unchecked Sendable {
    static let instance = Shared()

    private let lock = NSLock()
    private var nextRequest: Int32 = 0
    private var running: Set<Int32> = []
    private var answers: [Int32: [UInt8]] = [:]
    private var products: [String: Product] = [:]
    private var changes: Int32 = 0
    private var listening = false

    func begin() -> Int32 {
        lock.lock()
        defer { lock.unlock() }
        nextRequest = nextRequest == Int32.max ? 1 : nextRequest + 1
        running.insert(nextRequest)
        return nextRequest
    }

    func finish(_ request: Int32, _ answer: [String: Any]) {
        var bytes: [UInt8]
        if let data = try? JSONSerialization.data(withJSONObject: answer) {
            bytes = [UInt8](data)
        } else {
            bytes = Array("{\"ok\":false,\"error\":\"json\"}".utf8)
        }
        lock.lock()
        defer { lock.unlock() }
        if running.remove(request) != nil {
            answers[request] = bytes
        }
    }

    /// -1: still running. -2: no such request. Otherwise the answer's length in bytes; it is copied, and the request
    /// forgotten, when the buffer is large enough.
    func read(_ request: Int32, _ buffer: UnsafeMutablePointer<UInt8>?, _ capacity: Int32) -> Int32 {
        lock.lock()
        defer { lock.unlock() }
        if running.contains(request) {
            return -1
        }
        guard let bytes = answers[request] else {
            return -2
        }
        if let buffer = buffer, Int(capacity) >= bytes.count {
            for (index, byte) in bytes.enumerated() {
                buffer[index] = byte
            }
            answers[request] = nil
        }
        return Int32(bytes.count)
    }

    func remember(_ product: Product) {
        lock.lock()
        defer { lock.unlock() }
        products[product.id] = product
    }

    func product(_ id: String) -> Product? {
        lock.lock()
        defer { lock.unlock() }
        return products[id]
    }

    func changed() {
        lock.lock()
        defer { lock.unlock() }
        changes = changes == Int32.max ? 1 : changes + 1
    }

    func changeCount() -> Int32 {
        lock.lock()
        defer { lock.unlock() }
        return changes
    }

    /// True the first time only.
    func startListening() -> Bool {
        lock.lock()
        defer { lock.unlock() }
        if listening {
            return false
        }
        listening = true
        return true
    }
}

private func text(_ pointer: UnsafePointer<CChar>?) -> String {
    guard let pointer = pointer else {
        return ""
    }
    return String(cString: pointer)
}

/// Milliseconds since 1970 (UTC), or JSON null.
private func milliseconds(_ date: Date?) -> Any {
    guard let date = date else {
        return NSNull()
    }
    return Int64((date.timeIntervalSince1970 * 1000).rounded())
}

private func name(_ state: Product.SubscriptionInfo.RenewalState) -> String {
    if state == .subscribed {
        return "subscribed"
    }
    if state == .expired {
        return "expired"
    }
    if state == .inBillingRetryPeriod {
        return "inBillingRetryPeriod"
    }
    if state == .inGracePeriod {
        return "inGracePeriod"
    }
    if state == .revoked {
        return "revoked"
    }
    return "unknown"
}

private func name(_ unit: Product.SubscriptionPeriod.Unit) -> String {
    switch unit {
    case .day:
        return "day"
    case .week:
        return "week"
    case .month:
        return "month"
    case .year:
        return "year"
    @unknown default:
        return "unknown"
    }
}

/// The period is the introductory free trial.
private func isFreeTrial(_ transaction: Transaction) -> Bool {
    if #available(iOS 17.2, *) {
        guard let offer = transaction.offer else {
            return false
        }
        return offer.type == Transaction.OfferType.introductory && offer.paymentMode == Transaction.Offer.PaymentMode.freeTrial
    }
    // Before iOS 17.2 StoreKit tells the offer's type only; Vernuko's one introductory offer is the free trial.
    return transaction.offerType == Transaction.OfferType.introductory
}

/// 1 when this person may buy on this device (0: purchases are switched off, for example in Screen Time).
@_cdecl("vernuko_store_can_pay")
public func vernukoStoreCanPay() -> Int32 {
    return AppStore.canMakePayments ? 1 : 0
}

/// Starts listening for what the App Store reports by itself (renewals, approved Ask to Buy, refunds, purchases made
/// on another device). Call once at app start. Verified transactions are finished here: the app keeps no server
/// that would have to deliver anything first.
@_cdecl("vernuko_store_start")
public func vernukoStoreStart() {
    if !Shared.instance.startListening() {
        return
    }
    Task.detached(priority: .utility) {
        for await result in Transaction.updates {
            if case .verified(let transaction) = result {
                await transaction.finish()
            }
            Shared.instance.changed()
        }
    }
    Task.detached(priority: .utility) {
        for await _ in Product.SubscriptionInfo.Status.updates {
            Shared.instance.changed()
        }
    }
}

/// Grows whenever the App Store reported a change; the app asks for the subscription again when it differs.
@_cdecl("vernuko_store_changes")
public func vernukoStoreChanges() -> Int32 {
    return Shared.instance.changeCount()
}

/// See Shared.read.
@_cdecl("vernuko_store_poll")
public func vernukoStorePoll(_ request: Int32, _ buffer: UnsafeMutablePointer<UInt8>?, _ capacity: Int32) -> Int32 {
    return Shared.instance.read(request, buffer, capacity)
}

/// Products with their localized name, description and price; ids separated by commas.
/// {"ok":true,"products":[{"id","title","description","price","trialUnit","trialValue"}]} — the trial is given only
/// when this Apple Account can still get the introductory free trial.
@_cdecl("vernuko_store_products")
public func vernukoStoreProducts(_ ids: UnsafePointer<CChar>?) -> Int32 {
    let wanted = text(ids).split(separator: ",").map { String($0) }
    let request = Shared.instance.begin()
    Task {
        var answer: [String: Any]
        do {
            let found = try await Product.products(for: wanted)
            var items: [[String: Any]] = []
            for product in found {
                Shared.instance.remember(product)
                var item: [String: Any] = [
                    "id": product.id,
                    "title": product.displayName,
                    "description": product.description,
                    "price": product.displayPrice,
                ]
                if let subscription = product.subscription, let offer = subscription.introductoryOffer,
                   offer.paymentMode == Product.SubscriptionOffer.PaymentMode.freeTrial {
                    let eligible = await subscription.isEligibleForIntroOffer
                    if eligible {
                        item["trialUnit"] = name(offer.period.unit)
                        item["trialValue"] = offer.period.value * max(offer.periodCount, 1)
                    }
                }
                items.append(item)
            }
            answer = ["ok": true, "products": items]
        } catch {
            answer = ["ok": false, "error": error.localizedDescription]
        }
        Shared.instance.finish(request, answer)
    }
    return request
}

/// Apple's payment sheet for one product. {"state":"purchased"|"pending"|"cancelled"|"failed","error":…}
@_cdecl("vernuko_store_purchase")
public func vernukoStorePurchase(_ id: UnsafePointer<CChar>?) -> Int32 {
    let productID = text(id)
    let request = Shared.instance.begin()
    Task {
        var answer: [String: Any]
        do {
            var product = Shared.instance.product(productID)
            if product == nil {
                product = try await Product.products(for: [productID]).first
            }
            if let product = product {
                let result = try await product.purchase()
                switch result {
                case .success(let verification):
                    switch verification {
                    case .verified(let transaction):
                        await transaction.finish()
                        Shared.instance.changed()
                        answer = ["state": "purchased"]
                    case .unverified(_, let problem):
                        answer = ["state": "failed", "error": problem.localizedDescription]
                    }
                case .userCancelled:
                    answer = ["state": "cancelled"]
                case .pending:
                    answer = ["state": "pending"]
                @unknown default:
                    answer = ["state": "failed", "error": "unknown"]
                }
            } else {
                answer = ["state": "failed", "error": "product"]
            }
        } catch StoreKitError.userCancelled {
            answer = ["state": "cancelled"]
        } catch {
            answer = ["state": "failed", "error": error.localizedDescription]
        }
        Shared.instance.finish(request, answer)
    }
    return request
}

/// Asks the App Store again for this Apple Account's purchases ("restore purchases"; Apple may ask for the password).
/// {"ok":true} or {"ok":false,"cancelled":true|false,"error":…}
@_cdecl("vernuko_store_sync")
public func vernukoStoreSync() -> Int32 {
    let request = Shared.instance.begin()
    Task {
        var answer: [String: Any]
        do {
            try await AppStore.sync()
            answer = ["ok": true]
        } catch StoreKitError.userCancelled {
            answer = ["ok": false, "cancelled": true]
        } catch {
            answer = ["ok": false, "cancelled": false, "error": error.localizedDescription]
        }
        Shared.instance.finish(request, answer)
    }
    return request
}

/// What the App Store says now about this Apple Account's subscription to one product. Answered from the device's
/// own copy when there is no network.
/// {"ok":true} when it was never bought; {"ok":true,"unverified":true} when StoreKit could not verify Apple's
/// signature; otherwise {"ok":true,"subscription":{…}}:
///   entitled       Apple's own decision: the product is among the current entitlements (subscribed, or in Apple's
///                  billing grace period; never a refunded or revoked purchase)
///   expires        end of the period the latest transaction pays for
///   state, willAutoRenew, graceUntil   the renewal status, when it is about this product ("moved": the
///                  subscription continues with another product of the group)
///   signed         when Apple signed what is reported here
@_cdecl("vernuko_store_subscription")
public func vernukoStoreSubscription(_ id: UnsafePointer<CChar>?) -> Int32 {
    let productID = text(id)
    let request = Shared.instance.begin()
    Task {
        var answer: [String: Any] = ["ok": true]
        var entitled = false
        for await result in Transaction.currentEntitlements {
            if case .verified(let transaction) = result, transaction.productID == productID, transaction.revocationDate == nil {
                entitled = true
            }
        }
        if let latest = await Transaction.latest(for: productID) {
            switch latest {
            case .verified(let transaction):
                var item: [String: Any] = [
                    "productId": transaction.productID,
                    "transactionId": String(transaction.id),
                    "originalId": String(transaction.originalID),
                    "purchased": milliseconds(transaction.purchaseDate),
                    "expires": milliseconds(transaction.expirationDate),
                    "revoked": milliseconds(transaction.revocationDate),
                    "upgraded": transaction.isUpgraded,
                    "entitled": entitled,
                    "trial": isFreeTrial(transaction),
                    "signed": milliseconds(transaction.signedDate),
                ]
                if let status = await transaction.subscriptionStatus, case .verified(let renewal) = status.renewalInfo {
                    if renewal.currentProductID == productID {
                        item["state"] = name(status.state)
                        item["willAutoRenew"] = renewal.willAutoRenew && (renewal.autoRenewPreference ?? productID) == productID
                        item["graceUntil"] = milliseconds(renewal.gracePeriodExpirationDate)
                        item["signed"] = milliseconds(max(transaction.signedDate, renewal.signedDate))
                    } else {
                        item["state"] = "moved"
                    }
                }
                answer["subscription"] = item
            case .unverified:
                answer["unverified"] = true
            }
        }
        Shared.instance.finish(request, answer)
    }
    return request
}
