from google.protobuf.internal import containers as _containers
from google.protobuf import descriptor as _descriptor
from google.protobuf import message as _message
from collections.abc import Iterable as _Iterable, Mapping as _Mapping
from typing import ClassVar as _ClassVar, Optional as _Optional, Union as _Union

DESCRIPTOR: _descriptor.FileDescriptor

class OrderCalculationRequest(_message.Message):
    __slots__ = ("items",)
    ITEMS_FIELD_NUMBER: _ClassVar[int]
    items: _containers.RepeatedCompositeFieldContainer[CalculationItem]
    def __init__(self, items: _Optional[_Iterable[_Union[CalculationItem, _Mapping]]] = ...) -> None: ...

class CalculationItem(_message.Message):
    __slots__ = ("unit_price", "quantity")
    UNIT_PRICE_FIELD_NUMBER: _ClassVar[int]
    QUANTITY_FIELD_NUMBER: _ClassVar[int]
    unit_price: float
    quantity: int
    def __init__(self, unit_price: _Optional[float] = ..., quantity: _Optional[int] = ...) -> None: ...

class OrderCalculationResponse(_message.Message):
    __slots__ = ("subtotal", "discount", "total")
    SUBTOTAL_FIELD_NUMBER: _ClassVar[int]
    DISCOUNT_FIELD_NUMBER: _ClassVar[int]
    TOTAL_FIELD_NUMBER: _ClassVar[int]
    subtotal: float
    discount: float
    total: float
    def __init__(self, subtotal: _Optional[float] = ..., discount: _Optional[float] = ..., total: _Optional[float] = ...) -> None: ...
