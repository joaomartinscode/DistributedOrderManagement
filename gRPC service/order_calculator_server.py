
from concurrent import futures
import math
import grpc

import order_calculator_pb2
import order_calculator_pb2_grpc


class OrderCalculatorService(order_calculator_pb2_grpc.OrderCalculatorServicer):

    def CalculateOrder(self, request, context):

        if not request.items:
            context.abort(
                grpc.StatusCode.INVALID_ARGUMENT,
                "An order must contain at least one item."
            )

        subtotal = 0.0

        for item in request.items:

            if not math.isfinite(item.unit_price) or item.unit_price < 0:
                context.abort(
                    grpc.StatusCode.INVALID_ARGUMENT,
                    "Unit prices must be valid, non-negative numbers."
                )

            if item.quantity <= 0:
                context.abort(
                    grpc.StatusCode.INVALID_ARGUMENT,
                    "Item quantities must be greater than zero."
                )

            subtotal += item.unit_price * item.quantity

        discount = 0.0

        if subtotal >= 100.0:
            discount = subtotal * 0.10

        total = subtotal - discount

        subtotal = round(subtotal, 2)
        discount = round(discount, 2)
        total = round(total, 2)

        print(f"Subtotal: {subtotal:.2f} €")
        print(f"Discount: {discount:.2f} €")
        print(f"Total: {total:.2f} €")

        return order_calculator_pb2.OrderCalculationResponse(
            subtotal=subtotal,
            discount=discount,
            total=total
        )


def serve():

    server = grpc.server(
        futures.ThreadPoolExecutor(max_workers=10)
    )

    order_calculator_pb2_grpc.add_OrderCalculatorServicer_to_server(
        OrderCalculatorService(),
        server
    )

    server.add_insecure_port("[::]:50051")

    server.start()

    print("Order Calculator server started on port 50051")
    print("Waiting for requests...")

    server.wait_for_termination()


if __name__ == "__main__":
    serve()